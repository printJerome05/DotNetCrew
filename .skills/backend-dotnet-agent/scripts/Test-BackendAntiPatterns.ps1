<#
.SYNOPSIS
    Scans C# (.cs) and VB.NET (.vb) backend source files for high-severity reliability and performance anti-patterns.
.DESCRIPTION
    Windows PowerShell 5.1 compatible static analyzer for Pod 03 (backend-dotnet-agent).
    Detects:
      1. HttpClientSocketExhaustion          - Per-call 'new HttpClient()' / 'New HttpClient()' causing socket exhaustion.
      2. CaptiveScopedInBackgroundService    - Scoped services (DbContext/Repository/UnitOfWork) injected directly into BackgroundService/IHostedService constructors without IServiceScopeFactory.
      3. SyncOverAsync                       - Blocking '.Result', '.Wait()', or '.GetAwaiter().GetResult()' calls.
      4. MissingCancellationTokenOnEndpoint  - Async HTTP Controller actions or Minimal API async lambdas missing CancellationToken.
      5. SwallowedGenericException           - Generic catch (Exception) / Catch ex As Exception blocks that neither log, rethrow, nor return an error result.
    Uses .Extension filtering (never -Include with -LiteralPath) and emits clean structured JSON.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Path = (Get-Location).Path,

    [Parameter(Mandatory = $false)]
    [switch]$FailOnIssues
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Path)) {
    $errPayload = [PSCustomObject]@{
        scannedPath  = $Path
        filesScanned = 0
        issueCount   = 1
        passed       = $false
        error        = "Target path does not exist: $Path"
        issues       = @()
    }
    Write-Output ($errPayload | ConvertTo-Json -Depth 6)
    exit 1
}

$targetItem = Get-Item -LiteralPath $Path
$sourceFiles = @()

if ($targetItem.PSIsContainer) {
    $sourceFiles = @(
        Get-ChildItem -LiteralPath $targetItem.FullName -Recurse -File |
            Where-Object {
                ($_.Extension -eq '.cs' -or $_.Extension -eq '.vb') -and
                ($_.FullName -notmatch '[\\/](bin|obj|\.git|node_modules|\.vs)[\\/]')
            }
    )
}
else {
    if ($targetItem.Extension -eq '.cs' -or $targetItem.Extension -eq '.vb') {
        $sourceFiles = @($targetItem)
    }
}

$issues = New-Object System.Collections.Generic.List[object]

function Add-Issue {
    param(
        [string]$File,
        [int]$Line,
        [string]$Rule,
        [string]$Severity,
        [string]$Message,
        [string]$Snippet
    )
    $issues.Add([PSCustomObject]@{
        file     = $File
        line     = $Line
        rule     = $Rule
        severity = $Severity
        message  = $Message
        snippet  = $Snippet.Trim()
    })
}

foreach ($file in $sourceFiles) {
    $ext = $file.Extension.ToLowerInvariant()
    $isVb = ($ext -eq '.vb')
    $rawContent = [System.IO.File]::ReadAllText($file.FullName)
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    $lineCount = $lines.Length

    $hasSharedHttpClientField = $false
    if ($isVb) {
        if ($rawContent -match '(?im)\bShared\s+ReadOnly\s+\w+\s+As\s+(System\.Net\.Http\.)?HttpClient\b') {
            $hasSharedHttpClientField = $true
        }
    }
    else {
        if ($rawContent -match '(?m)\bstatic\s+readonly\s+(System\.Net\.Http\.)?HttpClient\b') {
            $hasSharedHttpClientField = $true
        }
    }

    $isServiceBaseFile = $rawContent -match '(?im)(:\s*.*?\bServiceBase\b|\bInherits\s+(System\.ServiceProcess\.)?ServiceBase\b)'

    # 1 & 3: Line-by-line checks for HttpClient instantiation and Sync-over-Async
    for ($i = 0; $i -lt $lineCount; $i++) {
        $lineText = $lines[$i]
        $trimmed = $lineText.Trim()

        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
        if ((-not $isVb -and $trimmed.StartsWith('//')) -or ($isVb -and $trimmed.StartsWith("'"))) { continue }

        # Rule 1: HttpClientSocketExhaustion
        $matchedNewHttp = $false
        if ($isVb) {
            if ($trimmed -match '(?i)\b(New\s+(System\.Net\.Http\.)?HttpClient\b|As\s+New\s+(System\.Net\.Http\.)?HttpClient\b)') {
                $matchedNewHttp = $true
            }
        }
        else {
            if ($trimmed -match '\bnew\s+(System\.Net\.Http\.)?HttpClient\s*(\(|\{)') {
                $matchedNewHttp = $true
            }
        }

        if ($matchedNewHttp) {
            $isStaticFieldLine = ($trimmed -match '\bstatic\s+readonly\b') -or ($trimmed -match '(?i)\bShared\s+ReadOnly\b')
            if (-not $isStaticFieldLine -and -not $hasSharedHttpClientField) {
                Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'HttpClientSocketExhaustion' -Severity 'High' `
                    -Message 'Avoid instantiating HttpClient directly per call; use IHttpClientFactory + AddStandardResilienceHandler (or a static/Shared ReadOnly pooled client on .NET Framework).' `
                    -Snippet $trimmed
            }
        }

        # Rule 3: SyncOverAsync (.Result, .Wait(), .GetAwaiter().GetResult())
        if ($trimmed -match '\.\s*GetAwaiter\s*\(\s*\)\s*\.\s*GetResult\s*\(') {
            Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'SyncOverAsync' -Severity 'High' `
                -Message 'Sync-over-async (.GetAwaiter().GetResult()) blocks threads and risks thread-pool starvation or deadlocks; use await / Await instead.' `
                -Snippet $trimmed
        }
        elseif ($trimmed -match '\.\s*Wait\s*\(') {
            $allowServiceStopWait = $isServiceBaseFile -and ($trimmed -match 'TimeSpan')
            if (-not $allowServiceStopWait) {
                Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'SyncOverAsync' -Severity 'High' `
                    -Message 'Blocking Task.Wait() risks thread-pool starvation and SynchronizationContext deadlocks; await the task asynchronously.' `
                    -Snippet $trimmed
            }
        }
        elseif ($trimmed -match '(?<![A-Za-z0-9_])\w+(\([^\)]*\))?\s*\.\s*Result\b') {
            # Exclude benign framework types/methods containing Result
            if ($trimmed -notmatch '\b(Task\.FromResult|TypedResults|Results|ActionResult|IActionResult|ValidationResult|AuthorizationResult|IdentityResult|DialogResult|ObjectResult|JsonResult|ContentResult|RouteData)\b' -and
                $trimmed -notmatch '(?i)\b(Property|Function)\s+Result\b') {
                # Check if likely awaiting/calling an async method or task variable (e.g. Async().Result or task.Result)
                if ($trimmed -match '(Async\s*\([^\)]*\)\s*\.\s*Result\b|[Tt]ask\w*\s*\.\s*Result\b|GetStringAsync|GetAsync|PostAsync|SendAsync|ReadAsStringAsync|ExecuteReaderAsync|ToListAsync|FirstOrDefaultAsync)') {
                    Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'SyncOverAsync' -Severity 'High' `
                        -Message 'Accessing Task.Result synchronously blocks request/worker threads; propagate async/await instead.' `
                        -Snippet $trimmed
                }
            }
        }
    }

    # Rule 2: CaptiveScopedInBackgroundService
    if ($isVb) {
        if ($rawContent -match '(?im)^\s*(Inherits\s+BackgroundService|Implements\s+IHostedService)\b') {
            for ($i = 0; $i -lt $lineCount; $i++) {
                if ($lines[$i] -match '(?i)\bPublic\s+Sub\s+New\s*\(') {
                    $ctorSig = $lines[$i]
                    $j = $i
                    while ($j + 1 -lt $lineCount -and $ctorSig -notmatch '\)') {
                        $j++
                        $ctorSig += ' ' + $lines[$j].Trim()
                    }
                    if ($ctorSig -match '(?i)\b\w*(DbContext|Repository|UnitOfWork|Scoped|IHttpContextAccessor)\b') {
                        Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'CaptiveScopedInBackgroundService' -Severity 'Critical' `
                            -Message 'Scoped dependency injected directly into Singleton BackgroundService/IHostedService constructor; inject IServiceScopeFactory and create a scope per tick/item.' `
                            -Snippet $lines[$i]
                    }
                }
            }
        }
    }
    else {
        # Check C# primary constructors on BackgroundService / IHostedService
        for ($i = 0; $i -lt $lineCount; $i++) {
            if ($lines[$i] -match '\bclass\s+(?<cls>\w+)') {
                $clsName = $Matches['cls']
                $headerWindow = $lines[$i]
                $k = $i
                while ($k + 1 -lt $lineCount -and $k -lt ($i + 8) -and $headerWindow -notmatch '\{') {
                    $k++
                    $headerWindow += ' ' + $lines[$k].Trim()
                }
                if ($headerWindow -match ':\s*[^{]*\b(BackgroundService|IHostedService)\b') {
                    # Primary constructor check
                    if ($headerWindow -match "\bclass\s+$clsName\s*\((?<pctor>[^\)]*)\)") {
                        $pctorParams = $Matches['pctor']
                        if ($pctorParams -match '\b\w*(DbContext|Repository|UnitOfWork|Scoped|IHttpContextAccessor)\b') {
                            Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'CaptiveScopedInBackgroundService' -Severity 'Critical' `
                                -Message 'Scoped dependency injected into BackgroundService/IHostedService primary constructor; inject IServiceScopeFactory and call CreateAsyncScope() per unit of work.' `
                                -Snippet $lines[$i]
                        }
                    }
                    # Explicit constructor check inside class body
                    for ($m = $i + 1; $m -lt $lineCount; $m++) {
                        if ($lines[$m] -match "\bpublic\s+$clsName\s*\(") {
                            $ctorSig = $lines[$m]
                            $n = $m
                            while ($n + 1 -lt $lineCount -and $n -lt ($m + 8) -and $ctorSig -notmatch '\)') {
                                $n++
                                $ctorSig += ' ' + $lines[$n].Trim()
                            }
                            if ($ctorSig -match '\b\w*(DbContext|Repository|UnitOfWork|Scoped|IHttpContextAccessor)\b') {
                                Add-Issue -File $file.FullName -Line ($m + 1) -Rule 'CaptiveScopedInBackgroundService' -Severity 'Critical' `
                                    -Message 'Scoped dependency injected directly into BackgroundService/IHostedService constructor; inject IServiceScopeFactory instead.' `
                                    -Snippet $lines[$m]
                            }
                        }
                    }
                }
            }
        }
    }

    # Rule 4: MissingCancellationTokenOnEndpoint
    if ($isVb) {
        for ($i = 0; $i -lt $lineCount; $i++) {
            if ($lines[$i] -match '(?i)<\s*Http(Get|Post|Put|Delete|Patch)\b') {
                for ($m = $i; $m -lt [Math]::Min($lineCount, $i + 6); $m++) {
                    if ($lines[$m] -match '(?i)\bPublic\s+Async\s+Function\s+\w+\s*\(') {
                        $sig = $lines[$m]
                        $n = $m
                        while ($n + 1 -lt $lineCount -and $n -lt ($m + 6) -and $sig -notmatch '\)\s*As\s+Task') {
                            $n++
                            $sig += ' ' + $lines[$n].Trim()
                        }
                        if ($sig -notmatch '\bCancellationToken\b') {
                            Add-Issue -File $file.FullName -Line ($m + 1) -Rule 'MissingCancellationTokenOnEndpoint' -Severity 'Medium' `
                                -Message 'Async HTTP action is missing a CancellationToken parameter to cancel downstream DB/HTTP I/O on client disconnect.' `
                                -Snippet $lines[$m]
                        }
                        break
                    }
                }
            }
        }
    }
    else {
        for ($i = 0; $i -lt $lineCount; $i++) {
            # Controller attribute check
            if ($lines[$i] -match '\[\s*Http(Get|Post|Put|Delete|Patch)\b') {
                for ($m = $i; $m -lt [Math]::Min($lineCount, $i + 6); $m++) {
                    if ($lines[$m] -match '\bpublic\s+async\s+(Value)?Task\b') {
                        $sig = $lines[$m]
                        $n = $m
                        while ($n + 1 -lt $lineCount -and $n -lt ($m + 6) -and $sig -notmatch '\)') {
                            $n++
                            $sig += ' ' + $lines[$n].Trim()
                        }
                        if ($sig -notmatch '\bCancellationToken\b') {
                            Add-Issue -File $file.FullName -Line ($m + 1) -Rule 'MissingCancellationTokenOnEndpoint' -Severity 'Medium' `
                                -Message 'Async Controller action is missing a CancellationToken parameter to propagate RequestAborted to I/O calls.' `
                                -Snippet $lines[$m]
                        }
                        break
                    }
                }
            }

            # Minimal API inline async lambda check
            if ($lines[$i] -match '\.\s*Map(Get|Post|Put|Delete|Patch)\s*\(') {
                $mapWindow = $lines[$i]
                $n = $i
                while ($n + 1 -lt $lineCount -and $n -lt ($i + 5) -and $mapWindow -notmatch '=>') {
                    $n++
                    $mapWindow += ' ' + $lines[$n].Trim()
                }
                if ($mapWindow -match '\basync\s*\((?<lparams>[^\)]*)\)\s*=>') {
                    $lambdaParams = $Matches['lparams']
                    if ($lambdaParams -notmatch '\bCancellationToken\b') {
                        Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'MissingCancellationTokenOnEndpoint' -Severity 'Medium' `
                            -Message 'Async Minimal API delegate is missing CancellationToken in its parameter list.' `
                            -Snippet $lines[$i]
                    }
                }
            }
        }
    }

    # Rule 5: SwallowedGenericException
    if ($isVb) {
        for ($i = 0; $i -lt $lineCount; $i++) {
            $trimmed = $lines[$i].Trim()
            if ($trimmed -match '(?i)^Catch(\s+\w+\s+As\s+(System\.)?Exception)?\s*$' -and $trimmed -notmatch '(?i)\bWhen\b') {
                $catchBody = ''
                $k = $i + 1
                while ($k -lt $lineCount) {
                    $bLine = $lines[$k].Trim()
                    if ($bLine -match '(?i)^(Catch\b|Finally\b|End\s+Try\b)') { break }
                    if (-not $bLine.StartsWith("'")) {
                        $catchBody += ' ' + $bLine
                    }
                    $k++
                }
                if ($catchBody -notmatch '(?i)\b(Throw|Log\w*|_logger|logger|Trace|EventLog|Console\.Error|Problem|StatusCode|InternalServerError|BadRequest|TryWriteAsync)\b') {
                    Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'SwallowedGenericException' -Severity 'High' `
                        -Message 'Generic Catch As Exception block swallows exceptions without logging, rethrowing, or returning a structured error response.' `
                        -Snippet $trimmed
                }
            }
        }
    }
    else {
        for ($i = 0; $i -lt $lineCount; $i++) {
            $trimmed = $lines[$i].Trim()
            if ($trimmed -match '^catch\s*(\(\s*(System\.)?Exception(\s+\w+)?\s*\))?\s*(\{.*)?$' -and $trimmed -notmatch '\bwhen\b') {
                $catchBody = ''
                $braceDepth = 0
                $opened = $false
                for ($k = $i; $k -lt [Math]::Min($lineCount, $i + 20); $k++) {
                    $cLine = $lines[$k]
                    $cleanLine = ($cLine -replace '//.*$', '')
                    foreach ($ch in $cleanLine.ToCharArray()) {
                        if ($ch -eq '{') { $braceDepth++; $opened = $true }
                        elseif ($ch -eq '}') { $braceDepth-- }
                    }
                    if ($k -gt $i) {
                        $catchBody += ' ' + $cleanLine.Trim()
                    }
                    elseif ($cleanLine -match '\{(?<inline>[^\}]+)\}') {
                        $catchBody += ' ' + $Matches['inline']
                    }
                    if ($opened -and $braceDepth -le 0) { break }
                }
                if ($opened -and $catchBody -notmatch '\b(throw|Log\w*|_logger|logger|Trace|EventLog|Console\.Error|Problem|StatusCode|InternalServerError|BadRequest|TryWriteAsync)\b') {
                    Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'SwallowedGenericException' -Severity 'High' `
                        -Message 'Generic catch (Exception) block swallows exceptions silently without structured logging, rethrowing, or ProblemDetails handling.' `
                        -Snippet $trimmed
                }
            }
        }
    }
}

$result = [PSCustomObject]@{
    scannedPath  = $targetItem.FullName
    filesScanned = $sourceFiles.Count
    issueCount   = $issues.Count
    passed       = ($issues.Count -eq 0)
    issues       = @($issues.ToArray())
}

Write-Output ($result | ConvertTo-Json -Depth 6)

if ($FailOnIssues -and $issues.Count -gt 0) {
    exit 1
}
exit 0
