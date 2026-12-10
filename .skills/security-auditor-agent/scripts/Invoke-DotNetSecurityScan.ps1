<#
.SYNOPSIS
    Read-only static security scanner for C#, VB.NET, Razor/Blazor, and .NET configuration files.
.DESCRIPTION
    Scans a file or directory for high-risk .NET vulnerability patterns without modifying any files:
      - Hardcoded database passwords, API keys, and secrets (.config, .json, .settings, .cs, .vb)
      - SQL Injection via string concatenation or raw string interpolation (EF Core, Dapper, ADO.NET C#/VB)
      - Unsafe RCE deserializers (BinaryFormatter, NetDataContractSerializer, SoapFormatter, TypeNameHandling.All/Auto)
      - Raw HTML / XSS sinks (@Html.Raw, Blazor MarkupString)
      - TLS certificate validation bypasses (ServerCertificateCustomValidationCallback returning true)
      - AllowAnonymous authorization hotspots
    Compatible with Windows PowerShell 5.1. Uses .Extension filtering (never -Include with -LiteralPath).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TargetPath,

    [Parameter(Mandatory = $false)]
    [switch]$CheckNuGet,

    [Parameter(Mandatory = $false)]
    [string]$OutputJsonPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $TargetPath)) {
    throw "TargetPath does not exist: $TargetPath"
}

$resolvedTarget = (Resolve-Path -LiteralPath $TargetPath).Path
$targetItem = Get-Item -LiteralPath $resolvedTarget

$supportedExtensions = @(
    '.cs', '.vb', '.cshtml', '.razor',
    '.config', '.json', '.settings', '.xml'
)

$excludedDirPattern = '[\\/](bin|obj|\.git|node_modules|packages|\.vs|TestResults)[\\/]'

$filesToScan = @()
if ($targetItem.PSIsContainer) {
    $filesToScan = @(
        Get-ChildItem -LiteralPath $resolvedTarget -Recurse -File -Force -ErrorAction SilentlyContinue |
        Where-Object {
            $ext = $_.Extension.ToLowerInvariant()
            ($supportedExtensions -contains $ext) -and ($_.FullName -notmatch $excludedDirPattern)
        }
    )
} else {
    $ext = $targetItem.Extension.ToLowerInvariant()
    if ($supportedExtensions -contains $ext) {
        $filesToScan = @($targetItem)
    }
}

$severityRank = @{
    'Critical' = 1
    'High'     = 2
    'Medium'   = 3
    'Low'      = 4
    'Info'     = 5
}

$findings = New-Object System.Collections.Generic.List[object]

function Add-SecurityFinding {
    param(
        [string]$RuleId,
        [string]$Severity,
        [string]$Category,
        [string]$FilePath,
        [int]$LineNumber,
        [string]$Snippet,
        [string]$Message,
        [string]$Recommendation
    )

    $trimmedSnippet = $Snippet.Trim()
    if ($trimmedSnippet.Length -gt 200) {
        $trimmedSnippet = $trimmedSnippet.Substring(0, 200) + '...'
    }

    $findings.Add([pscustomobject]@{
        RuleId         = $RuleId
        Severity       = $Severity
        SeverityOrder  = $severityRank[$Severity]
        Category       = $Category
        File           = $FilePath
        Line           = $LineNumber
        Snippet        = $trimmedSnippet
        Message        = $Message
        Recommendation = $Recommendation
    })
}

$placeholderRegex = '(?i)(YOUR_|REPLACE_ME|CHANGE_ME|<password>|<\w+>|\$\{[^}]+\}|\{\{[^}]+\}\}|__\w+__|example|dummy|placeholder)'

foreach ($file in $filesToScan) {
    $ext = $file.Extension.ToLowerInvariant()
    $lines = @()
    try {
        $lines = [System.IO.File]::ReadAllLines($file.FullName)
    } catch {
        continue
    }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $lineNum = $i + 1
        $trimmed = $line.Trim()

        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }

        # Skip pure single-line comments in C# and VB.NET to avoid false positives on explanatory comments
        if (($ext -eq '.cs') -and $trimmed.StartsWith('//')) { continue }
        if (($ext -eq '.vb') -and ($trimmed.StartsWith("'") -or $trimmed.StartsWith('REM ', [System.StringComparison]::OrdinalIgnoreCase))) { continue }

        # 1. Hardcoded Secrets / Passwords / API Keys (SEC001 - Critical)
        $hasConnPassword = $line -match '(?i)(Password|Pwd)\s*=\s*([^;"''\s]+)'
        if ($hasConnPassword) {
            $pwdVal = $Matches[2]
            if (($pwdVal -notmatch $placeholderRegex) -and ($pwdVal -ne '""') -and ($pwdVal -ne "''")) {
                Add-SecurityFinding -RuleId 'SEC001' -Severity 'Critical' -Category 'HardcodedSecret' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message 'Hardcoded database password detected in connection string.' `
                    -Recommendation 'Remove plaintext password from source/config; use Managed Identity, Windows Integrated Security, Secret Manager, Key Vault, or environment variables (and rotate exposed credentials).'
            }
        }

        $hasNamedSecret = $line -match '(?i)["'']?(ApiKey|ApiSecret|ClientSecret|JwtSecret|SigningKey|SecretKey|AccessToken|SmtpPassword)["'']?\s*[:=]\s*["'']([A-Za-z0-9_\-\/\+=!@#\$%\^&\*\.]{10,})["'']'
        if ($hasNamedSecret) {
            $secVal = $Matches[2]
            if ($secVal -notmatch $placeholderRegex) {
                Add-SecurityFinding -RuleId 'SEC001' -Severity 'Critical' -Category 'HardcodedSecret' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message "Hardcoded secret or API key assigned to '$($Matches[1])'." `
                    -Recommendation 'Move secret out of tracked files into user-secrets, Azure Key Vault, AWS Secrets Manager, or environment variables, and rotate the compromised key.'
            }
        }

        if ($line -match '(sk_live_[0-9a-zA-Z]{16,}|ghp_[0-9a-zA-Z]{20,}|AKIA[0-9A-Z]{16}|AccountKey=[A-Za-z0-9\+\/]{32,}={0,2})') {
            Add-SecurityFinding -RuleId 'SEC001' -Severity 'Critical' -Category 'HardcodedSecret' `
                -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                -Message 'High-confidence cloud/provider credential token pattern detected.' `
                -Recommendation 'Revoke and rotate the credential immediately and inject secrets via a secure vault at runtime.'
        }

        # Code-specific rules (.cs, .vb, .cshtml, .razor)
        if (@('.cs', '.vb', '.cshtml', '.razor') -contains $ext) {

            # 2. SQL Injection via Concatenation or Interpolation (SEC002 - Critical)
            $isSafeFormattableEf = $line -match '\b(FromSqlInterpolated|ExecuteSqlInterpolated|ExecuteSqlInterpolatedAsync|FromSql|ExecuteSql|ExecuteSqlAsync)\s*\('
            $isRawEfSql = $line -match '\b(FromSqlRaw|ExecuteSqlRaw|ExecuteSqlRawAsync|ExecuteSqlCommand)\s*\(\s*(\$"|String\.Format|string\.Format|[^)]*[\+&]\s*[A-Za-z_])'
            $isConcatSqlKeyword = (-not $isSafeFormattableEf) -and (
                $line -match '(?i)(\$"[ \t]*(SELECT|INSERT\s+INTO|UPDATE\s+\w+\s+SET|DELETE\s+FROM|EXEC\s+)\b[^"]*\{[^}]+\})' -or
                $line -match '(?i)("[ \t]*(SELECT|INSERT\s+INTO|UPDATE\s+\w+\s+SET|DELETE\s+FROM|EXEC\s+)\b[^"]*"\s*[\+&]\s*[A-Za-z_])' -or
                $line -match '(?i)(WHERE\s+[\w\.\[\]]+\s*(=|LIKE|IN)\s*''?"\s*[\+&]\s*[A-Za-z_])'
            )
            $isDapperOrAdoConcat = (-not $isSafeFormattableEf) -and (
                $line -match '\b(SqlCommand|OleDbCommand|SqlDataAdapter|CommandText)\b[^\r\n]*(\$"|String\.Format|string\.Format|[\+&]\s*[A-Za-z_])' -or
                $line -match '\.(Query|QueryAsync|QueryFirst|QueryFirstOrDefault|QuerySingle|Execute|ExecuteAsync)(<[^>]+>)?\s*\(\s*(\$"|[^,)]*[\+&]\s*[A-Za-z_])'
            )

            if ($isRawEfSql -or $isConcatSqlKeyword -or $isDapperOrAdoConcat) {
                Add-SecurityFinding -RuleId 'SEC002' -Severity 'Critical' -Category 'SqlInjection' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message 'Potential SQL Injection via string concatenation or raw string interpolation.' `
                    -Recommendation 'Use parameterized SQL (@Param with SqlCommand.Parameters / Dapper anonymous parameters) or EF Core FromSql / FromSqlInterpolated.'
            }

            # 3. Insecure Deserialization (SEC003 - Critical)
            if ($line -match '\b(BinaryFormatter|NetDataContractSerializer|SoapFormatter|LosFormatter|ObjectStateFormatter|SimpleTypeResolver)\b') {
                Add-SecurityFinding -RuleId 'SEC003' -Severity 'Critical' -Category 'InsecureDeserialization' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message "Unsafe deserializer '$($Matches[1])' enables arbitrary Remote Code Execution on untrusted payloads." `
                    -Recommendation 'Migrate to System.Text.Json (with explicit DTOs) or protobuf-net / DataContractSerializer with known fixed types.'
            }

            if ($line -match 'TypeNameHandling\s*\.\s*(All|Auto|Objects|Arrays)\b') {
                Add-SecurityFinding -RuleId 'SEC003' -Severity 'Critical' -Category 'InsecureDeserialization' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message "Newtonsoft.Json TypeNameHandling.$($Matches[1]) permits polymorphic gadget Remote Code Execution." `
                    -Recommendation 'Set TypeNameHandling.None (default) or migrate to System.Text.Json with explicit [JsonDerivedType] allowlists.'
            }

            # 4. TLS Certificate Validation Bypass (SEC004 - High)
            if ($line -match 'DangerousAcceptAnyServerCertificateValidator' -or
                $line -match '(?i)(ServerCertificateCustomValidationCallback|ServerCertificateValidationCallback)\s*(\+=|=)[^\r\n]*(=>\s*true|\bReturn\s+True\b)') {
                Add-SecurityFinding -RuleId 'SEC004' -Severity 'High' -Category 'TlsValidationBypass' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message 'TLS server certificate validation is bypassed, exposing traffic to MITM interception.' `
                    -Recommendation 'Remove custom true-returning certificate callback and trust proper CA/enterprise root certificates.'
            }

            # 5. Raw HTML / XSS Sinks (SEC005 - High)
            if ($line -match '@Html\.Raw\s*\(' -or $line -match '\bnew\s+MarkupString\s*\(' -or $line -match '\(\s*MarkupString\s*\)') {
                Add-SecurityFinding -RuleId 'SEC005' -Severity 'High' -Category 'CrossSiteScripting' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message 'Unencoded HTML rendering sink (@Html.Raw / MarkupString) detected.' `
                    -Recommendation 'Use standard Razor/Blazor encoded output, or sanitize untrusted HTML server-side via an allowlist sanitizer before rendering.'
            }

            # 6. AllowAnonymous Authorization Hotspot (SEC006 - Medium)
            if ($line -match '\[\s*AllowAnonymous\s*\]' -or $line -match '<\s*AllowAnonymous\s*(\(\s*\))?\s*>' -or $line -match '\.AllowAnonymous\s*\(\s*\)') {
                Add-SecurityFinding -RuleId 'SEC006' -Severity 'Medium' -Category 'AuthorizationHotspot' `
                    -FilePath $file.FullName -LineNumber $lineNum -Snippet $line `
                    -Message 'AllowAnonymous endpoint/controller detected; verify it does not expose privileged actions or override action-level [Authorize].' `
                    -Recommendation 'Confirm anonymous access is intentional and ensure [AllowAnonymous] is never placed on a controller class containing protected actions.'
            }
        }
    }
}

# Optional read-only NuGet vulnerability check
if ($CheckNuGet -and $targetItem.PSIsContainer) {
    $slnOrProj = @(
        Get-ChildItem -LiteralPath $resolvedTarget -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { @('.sln', '.slnx', '.csproj', '.vbproj') -contains $_.Extension.ToLowerInvariant() } |
        Select-Object -First 1
    )
    if ($slnOrProj.Count -gt 0 -and (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        try {
            $nugetOut = & dotnet list $slnOrProj[0].FullName package --vulnerable --include-transitive 2>&1 | Out-String
            if ($nugetOut -match '(?i)>\s+([\w\.\-]+)\s+.*?\b(Critical|High|Moderate|Low)\b') {
                Add-SecurityFinding -RuleId 'SEC007' -Severity 'High' -Category 'VulnerableNuGetPackage' `
                    -FilePath $slnOrProj[0].FullName -LineNumber 1 -Snippet ($nugetOut -replace '\s+', ' ') `
                    -Message 'Vulnerable NuGet package(s) reported by dotnet list package --vulnerable.' `
                    -Recommendation 'Upgrade affected direct or pinned transitive NuGet packages and re-verify.'
            }
        } catch {
            # Non-fatal when offline or un-restored
        }
    }
}

$sortedFindings = @(
    $findings | Sort-Object -Property SeverityOrder, File, Line | ForEach-Object {
        [ordered]@{
            RuleId         = $_.RuleId
            Severity       = $_.Severity
            Category       = $_.Category
            File           = $_.File
            Line           = $_.Line
            Snippet        = $_.Snippet
            Message        = $_.Message
            Recommendation = $_.Recommendation
        }
    }
)

$critCount = @($sortedFindings | Where-Object { $_.Severity -eq 'Critical' }).Count
$highCount = @($sortedFindings | Where-Object { $_.Severity -eq 'High' }).Count
$medCount  = @($sortedFindings | Where-Object { $_.Severity -eq 'Medium' }).Count
$lowCount  = @($sortedFindings | Where-Object { $_.Severity -eq 'Low' }).Count
$infoCount = @($sortedFindings | Where-Object { $_.Severity -eq 'Info' }).Count

$report = [ordered]@{
    Scanner          = 'Invoke-DotNetSecurityScan'
    Mode             = 'ReadOnly'
    TimestampUtc     = (Get-Date).ToUniversalTime().ToString('o')
    TargetPath       = $resolvedTarget
    ScannedFileCount = $filesToScan.Count
    PassedGate       = (($critCount -eq 0) -and ($highCount -eq 0))
    Summary          = [ordered]@{
        Critical = $critCount
        High     = $highCount
        Medium   = $medCount
        Low      = $lowCount
        Info     = $infoCount
        Total    = $sortedFindings.Count
    }
    Findings         = $sortedFindings
}

$json = $report | ConvertTo-Json -Depth 6
if (-not [string]::IsNullOrWhiteSpace($OutputJsonPath)) {
    [System.IO.File]::WriteAllText($OutputJsonPath, $json, [System.Text.Encoding]::UTF8)
}

Write-Output $json
