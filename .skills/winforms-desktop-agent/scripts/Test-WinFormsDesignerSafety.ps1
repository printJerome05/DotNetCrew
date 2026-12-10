<#
.SYNOPSIS
    Scans WinForms & Desktop C# (.cs) and VB.NET (.vb) files for Visual Studio Designer serialization hazards, UI-thread deadlocks, and GDI+ leaks.
.DESCRIPTION
    Windows PowerShell 5.1 compatible static analyzer for Pod 04 (winforms-desktop-agent).
    Detects:
      1. ForbiddenLogicInInitializeComponent - Control flow (if/for/foreach/while/Select Case) or DB/HTTP calls inside InitializeComponent().
      2. MissingFormDesignerPair             - Partial Form/UserControl calling InitializeComponent() without a matching *.Designer.cs/*.Designer.vb, or orphaned *.Designer.* missing its code-behind file.
      3. UiThreadSyncOverAsync               - Blocking .Result, .Wait(), or .GetAwaiter().GetResult() calls in UI forms/controls.
      4. UndisposedGdiObject                 - Transient new Bitmap/Font/Pen/SolidBrush/LinearGradientBrush outside InitializeComponent() lacking using/Using or .Dispose().
    Uses .Extension and .Name filtering (never -Include with -LiteralPath) and outputs clean JSON.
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
    $isDesignerFile = ($file.Name -match '(?i)\.Designer\.(cs|vb)$')
    $rawContent = [System.IO.File]::ReadAllText($file.FullName)
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    $lineCount = $lines.Length

    # -------------------------------------------------------------------------
    # Rule 2: MissingFormDesignerPair
    # -------------------------------------------------------------------------
    if ($isDesignerFile) {
        $baseCodeName = $file.Name -replace '(?i)\.Designer\.(cs|vb)$', '.$1'
        $expectedCodeBehind = Join-Path $file.DirectoryName $baseCodeName
        $definesInitComp = $rawContent -match '(?im)\b(void|Sub)\s+InitializeComponent\s*\('
        if ($definesInitComp -and -not (Test-Path -LiteralPath $expectedCodeBehind)) {
            Add-Issue -File $file.FullName -Line 1 -Rule 'MissingFormDesignerPair' -Severity 'High' `
                -Message "Orphaned WinForms Designer file '$($file.Name)' is missing its companion code-behind file '$baseCodeName'." `
                -Snippet $file.Name
        }
    }
    else {
        # Check if this is a WinForms Form/UserControl code-behind expecting an external Designer file
        $inheritsWinFormsSurface = $false
        if ($isVb) {
            if ($rawContent -match '(?im)^\s*Inherits\s+(System\.Windows\.Forms\.)?(Form|UserControl)\b') {
                $inheritsWinFormsSurface = $true
            }
        }
        else {
            if ($rawContent -match '(?m)\bpartial\s+class\s+\w+\s*:\s*(System\.Windows\.Forms\.)?(Form|UserControl)\b') {
                $inheritsWinFormsSurface = $true
            }
        }

        $callsInitComp = $rawContent -match '\bInitializeComponent\s*\(\s*\)'
        $definesInitCompInSameFile = $rawContent -match '(?im)\b(void|Sub)\s+InitializeComponent\s*\('

        if (($inheritsWinFormsSurface -or $callsInitComp) -and $callsInitComp -and -not $definesInitCompInSameFile -and ($file.Name -notmatch '(?i)\.xaml\.(cs|vb)$')) {
            $stem = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
            $expectedDesigner = Join-Path $file.DirectoryName ($stem + '.Designer' + $ext)
            if (-not (Test-Path -LiteralPath $expectedDesigner)) {
                Add-Issue -File $file.FullName -Line 1 -Rule 'MissingFormDesignerPair' -Severity 'High' `
                    -Message "Form/UserControl '$($file.Name)' calls InitializeComponent() without a matching '$($stem + '.Designer' + $ext)' file." `
                    -Snippet $file.Name
            }
        }
    }

    # -------------------------------------------------------------------------
    # Track InitializeComponent() line range & Rule 1: ForbiddenLogicInInitializeComponent
    # -------------------------------------------------------------------------
    $initCompStart = -1
    $initCompEnd = -1

    if ($isVb) {
        for ($i = 0; $i -lt $lineCount; $i++) {
            if ($lines[$i] -match '(?i)^\s*(Private\s+)?Sub\s+InitializeComponent\s*\(\s*\)') {
                $initCompStart = $i
                for ($k = $i + 1; $k -lt $lineCount; $k++) {
                    if ($lines[$k] -match '(?i)^\s*End\s+Sub\b') {
                        $initCompEnd = $k
                        break
                    }
                }
                break
            }
        }
    }
    else {
        for ($i = 0; $i -lt $lineCount; $i++) {
            if ($lines[$i] -match '\bvoid\s+InitializeComponent\s*\(\s*\)') {
                $initCompStart = $i
                $braceDepth = 0
                $opened = $false
                for ($k = $i; $k -lt $lineCount; $k++) {
                    $clean = ($lines[$k] -replace '//.*$', '')
                    foreach ($ch in $clean.ToCharArray()) {
                        if ($ch -eq '{') { $braceDepth++; $opened = $true }
                        elseif ($ch -eq '}') { $braceDepth-- }
                    }
                    if ($opened -and $braceDepth -le 0) {
                        $initCompEnd = $k
                        break
                    }
                }
                break
            }
        }
    }

    if ($initCompStart -ge 0 -and $initCompEnd -gt $initCompStart) {
        for ($i = $initCompStart + 1; $i -lt $initCompEnd; $i++) {
            $trimmed = $lines[$i].Trim()
            if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
            if ((-not $isVb -and $trimmed.StartsWith('//')) -or ($isVb -and $trimmed.StartsWith("'"))) { continue }

            $forbiddenHit = $null
            if ($isVb) {
                if ($trimmed -match '(?i)^(If\b|ElseIf\b|For\b|For\s+Each\b|While\b|Do\s+While\b|Select\s+Case\b|Try\b)') {
                    $forbiddenHit = 'Control-flow or Try/Catch statement inside InitializeComponent() breaks Visual Studio WinForms Designer serialization.'
                }
            }
            else {
                if ($trimmed -match '^(if|else\s+if|for|foreach|while|switch|try)\b[\s\(]*') {
                    $forbiddenHit = 'Control-flow or try/catch statement inside InitializeComponent() breaks Visual Studio WinForms Designer serialization.'
                }
            }

            if (-not $forbiddenHit -and $trimmed -match '(?i)\b(SqlCommand|SqlConnection|SqlDataAdapter|DbContext|HttpClient|WebClient|ExecuteReader|ExecuteNonQuery|GetStringAsync)\b') {
                $forbiddenHit = 'Database or HTTP I/O inside InitializeComponent() executes inside Visual Studio Designer and breaks form loading; move to OnLoad/Presenter.'
            }

            if ($forbiddenHit) {
                Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'ForbiddenLogicInInitializeComponent' -Severity 'Critical' `
                    -Message $forbiddenHit `
                    -Snippet $trimmed
            }
        }
    }

    # -------------------------------------------------------------------------
    # Rule 3 (UiThreadSyncOverAsync) & Rule 4 (UndisposedGdiObject) outside InitializeComponent()
    # -------------------------------------------------------------------------
    for ($i = 0; $i -lt $lineCount; $i++) {
        if ($initCompStart -ge 0 -and $i -ge $initCompStart -and $i -le $initCompEnd) {
            continue
        }

        $trimmed = $lines[$i].Trim()
        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
        if ((-not $isVb -and $trimmed.StartsWith('//')) -or ($isVb -and $trimmed.StartsWith("'"))) { continue }

        # Rule 3: UiThreadSyncOverAsync
        if ($trimmed -match '\.\s*GetAwaiter\s*\(\s*\)\s*\.\s*GetResult\s*\(') {
            Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'UiThreadSyncOverAsync' -Severity 'Critical' `
                -Message 'Sync-over-async (.GetAwaiter().GetResult()) deadlocks WindowsFormsSynchronizationContext / WPF Dispatcher; make event handler async and await.' `
                -Snippet $trimmed
        }
        elseif ($trimmed -match '\.\s*Wait\s*\(') {
            Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'UiThreadSyncOverAsync' -Severity 'Critical' `
                -Message 'Blocking Task.Wait() on the UI thread freezes the message pump and risks permanent SynchronizationContext deadlock.' `
                -Snippet $trimmed
        }
        elseif ($trimmed -match '(?<![A-Za-z0-9_])\w+(\([^\)]*\))?\s*\.\s*Result\b') {
            if ($trimmed -notmatch '\b(DialogResult|Task\.FromResult|ValidationResult|BindingCompleteState)\b' -and
                $trimmed -notmatch '(?i)\b(Property|Function)\s+Result\b') {
                if ($trimmed -match '(Async\s*\([^\)]*\)\s*\.\s*Result\b|[Tt]ask\w*\s*\.\s*Result\b|GetStringAsync|GetAsync|PostAsync|SendAsync|ToListAsync|FirstOrDefaultAsync|Load\w*Async|Save\w*Async)') {
                    Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'UiThreadSyncOverAsync' -Severity 'Critical' `
                        -Message 'Accessing .Result on an async Task inside desktop UI code deadlocks the UI thread; use async/await with FormClosing CancellationToken.' `
                        -Snippet $trimmed
                }
            }
        }

        # Rule 4: UndisposedGdiObject
        $gdiMatch = $false
        if ($isVb) {
            if ($trimmed -match '(?i)\bNew\s+(System\.Drawing\.(Drawing2D\.)?)?(Bitmap|Font|Pen|SolidBrush|LinearGradientBrush)\s*\(') {
                $gdiMatch = $true
            }
        }
        else {
            if ($trimmed -match '\bnew\s+(System\.Drawing\.(Drawing2D\.)?)?(Bitmap|Font|Pen|SolidBrush|LinearGradientBrush)\s*\(') {
                $gdiMatch = $true
            }
        }

        if ($gdiMatch) {
            $hasUsing = $false
            if ($isVb) {
                if ($trimmed -match '(?i)^Using\b') { $hasUsing = $true }
            }
            else {
                if ($trimmed -match '^\s*(await\s+)?using\b') { $hasUsing = $true }
            }

            if (-not $hasUsing) {
                # Check if disposed nearby within the next 20 lines or inside class Dispose method
                $disposedNearby = $false
                $varName = $null

                if ($isVb -and $trimmed -match '(?i)\bDim\s+(?<v>\w+)\b') {
                    $varName = $Matches['v']
                }
                elseif (-not $isVb -and $trimmed -match '\b(var|Bitmap|Font|Pen|SolidBrush|LinearGradientBrush|Brush|Image)\s+(?<v>\w+)\s*=') {
                    $varName = $Matches['v']
                }
                elseif ($trimmed -match '^(this\.|Me\.)?(?<field>_?\w+)\s*=') {
                    $candidateField = $Matches['field']
                    if ($rawContent -match "(?i)\b$([Regex]::Escape($candidateField))\s*\??\.\s*Dispose\s*\(") {
                        $disposedNearby = $true
                    }
                }

                if (-not $disposedNearby -and $varName) {
                    $lookAheadMax = [Math]::Min($lineCount, $i + 25)
                    for ($d = $i + 1; $d -lt $lookAheadMax; $d++) {
                        if ($lines[$d] -match "\b$([Regex]::Escape($varName))\s*\??\.\s*Dispose\s*\(") {
                            $disposedNearby = $true
                            break
                        }
                    }
                }

                if (-not $disposedNearby) {
                    Add-Issue -File $file.FullName -Line ($i + 1) -Rule 'UndisposedGdiObject' -Severity 'High' `
                        -Message 'GDI+ object (Bitmap/Font/Pen/Brush) allocated without using/Using or deterministic .Dispose(), risking the 10,000 GDI handle process crash.' `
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
