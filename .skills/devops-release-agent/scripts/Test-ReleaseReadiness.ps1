<#
.SYNOPSIS
    Automated release-readiness auditor for C# and VB.NET desktop and server projects.
.DESCRIPTION
    Audits a .NET solution or project folder for high-risk production release blockers:
      - REL001 (Critical): <PublishTrimmed>true</PublishTrimmed> enabled on WinForms or WPF projects
      - REL002 (Critical): Database.Migrate() / MigrateAsync() called inside Program.cs/vb or Startup.cs/vb
      - REL003 (High):     <DebugType>none</DebugType> or <DebugSymbols>false</DebugSymbols> stripping PDB symbols
      - REL004 (High):     Hardcoded localhost / 127.0.0.1 URLs inside appsettings.Production.json or Web.Release.config
      - REL005 (Medium):   Missing health check wiring (AddHealthChecks / MapHealthChecks) in ASP.NET Core Web projects
    Outputs a deterministic JSON readiness report with a 0-100 ReadinessScore.
    Compatible with Windows PowerShell 5.1. Uses .Extension checks (never -Include with -LiteralPath).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TargetPath,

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

$relevantExtensions = @(
    '.csproj', '.vbproj', '.props', '.targets', '.pubxml',
    '.cs', '.vb', '.json', '.config'
)

$excludedDirPattern = '[\\/](bin|obj|\.git|node_modules|packages|\.vs|TestResults)[\\/]'

$allFiles = @()
if ($targetItem.PSIsContainer) {
    $allFiles = @(
        Get-ChildItem -LiteralPath $resolvedTarget -Recurse -File -Force -ErrorAction SilentlyContinue |
        Where-Object {
            $ext = $_.Extension.ToLowerInvariant()
            ($relevantExtensions -contains $ext) -and ($_.FullName -notmatch $excludedDirPattern)
        }
    )
} else {
    $ext = $targetItem.Extension.ToLowerInvariant()
    if ($relevantExtensions -contains $ext) {
        $allFiles = @($targetItem)
    }
}

$severityRank = @{
    'Critical' = 1
    'High'     = 2
    'Medium'   = 3
    'Low'      = 4
    'Info'     = 5
}

$severityPenalty = @{
    'Critical' = 35
    'High'     = 20
    'Medium'   = 10
    'Low'      = 5
    'Info'     = 0
}

$findings = New-Object System.Collections.Generic.List[object]

function Add-ReleaseFinding {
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
        Penalty        = $severityPenalty[$Severity]
        Category       = $Category
        File           = $FilePath
        Line           = $LineNumber
        Snippet        = $trimmedSnippet
        Message        = $Message
        Recommendation = $Recommendation
    })
}

# Check whether any Directory.Build.props in scope sets PublishTrimmed=true globally
$globalTrimmedProps = @(
    $allFiles | Where-Object { $_.Name -ieq 'Directory.Build.props' } | Where-Object {
        ([System.IO.File]::ReadAllText($_.FullName)) -match '(?i)<\s*PublishTrimmed\s*>\s*true\s*<\s*/\s*PublishTrimmed\s*>'
    }
)

# 1. Audit Project & MSBuild/Publish XML Files (.csproj, .vbproj, .props, .pubxml)
$projectFiles = @($allFiles | Where-Object { @('.csproj', '.vbproj') -contains $_.Extension.ToLowerInvariant() })
$msbuildXmlFiles = @($allFiles | Where-Object { @('.csproj', '.vbproj', '.props', '.pubxml') -contains $_.Extension.ToLowerInvariant() })

# Check REL003 (<DebugType>none or <DebugSymbols>false) across all MSBuild / PublishProfile XML files
foreach ($xmlFile in $msbuildXmlFiles) {
    $lines = @()
    try { $lines = [System.IO.File]::ReadAllLines($xmlFile.FullName) } catch { continue }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $lineNum = $i + 1
        if ($line -match '(?i)<\s*DebugType\s*>\s*none\s*<\s*/\s*DebugType\s*>' -or
            $line -match '(?i)<\s*DebugSymbols\s*>\s*false\s*<\s*/\s*DebugSymbols\s*>') {
            Add-ReleaseFinding -RuleId 'REL003' -Severity 'High' -Category 'MissingPdbSymbols' `
                -FilePath $xmlFile.FullName -LineNumber $lineNum -Snippet $line `
                -Message 'PDB debug symbols are disabled (<DebugType>none or <DebugSymbols>false), stripping line numbers from production crash stack traces.' `
                -Recommendation 'Set <DebugType>portable</DebugType> (or embedded for single-file tools) and <DebugSymbols>true</DebugSymbols> in Release builds.'
        }
    }
}

foreach ($proj in $projectFiles) {
    $projText = ''
    $projLines = @()
    try {
        $projText = [System.IO.File]::ReadAllText($proj.FullName)
        $projLines = [System.IO.File]::ReadAllLines($proj.FullName)
    } catch {
        continue
    }

    $projDir = $proj.DirectoryName

    $isDesktopUi = (
        ($projText -match '(?i)<\s*UseWindowsForms\s*>\s*true\s*<\s*/\s*UseWindowsForms\s*>') -or
        ($projText -match '(?i)<\s*UseWPF\s*>\s*true\s*<\s*/\s*UseWPF\s*>') -or
        ($projText -match '(?i)Include\s*=\s*"System\.Windows\.Forms"') -or
        ($projText -match '(?i)Include\s*=\s*"PresentationFramework"')
    )

    if ($isDesktopUi) {
        # Check project file itself for PublishTrimmed=true
        for ($i = 0; $i -lt $projLines.Count; $i++) {
            if ($projLines[$i] -match '(?i)<\s*PublishTrimmed\s*>\s*true\s*<\s*/\s*PublishTrimmed\s*>') {
                Add-ReleaseFinding -RuleId 'REL001' -Severity 'Critical' -Category 'UnsafeDesktopTrimming' `
                    -FilePath $proj.FullName -LineNumber ($i + 1) -Snippet $projLines[$i] `
                    -Message 'PublishTrimmed=true is enabled on a WinForms/WPF project; ILLink trimming strips runtime reflection metadata required by DataBindings, DataGridView, XAML, and .resx resources.' `
                    -Recommendation 'Set <PublishTrimmed>false</PublishTrimmed> and use <PublishReadyToRun>true</PublishReadyToRun> or Velopack delta updates instead.'
            }
        }

        # Check .pubxml profiles under this desktop project directory
        $projPubXmls = @(
            $allFiles | Where-Object {
                ($_.Extension.ToLowerInvariant() -eq '.pubxml') -and
                ($_.FullName.StartsWith($projDir + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase))
            }
        )
        foreach ($pubXml in $projPubXmls) {
            $pubLines = [System.IO.File]::ReadAllLines($pubXml.FullName)
            for ($j = 0; $j -lt $pubLines.Count; $j++) {
                if ($pubLines[$j] -match '(?i)<\s*PublishTrimmed\s*>\s*true\s*<\s*/\s*PublishTrimmed\s*>') {
                    Add-ReleaseFinding -RuleId 'REL001' -Severity 'Critical' -Category 'UnsafeDesktopTrimming' `
                        -FilePath $pubXml.FullName -LineNumber ($j + 1) -Snippet $pubLines[$j] `
                        -Message "Publish profile enables PublishTrimmed=true for desktop UI project '$($proj.Name)'." `
                        -Recommendation 'Set <PublishTrimmed>false</PublishTrimmed> in the desktop publish profile.'
                }
            }
        }

        # Check global Directory.Build.props PublishTrimmed affecting desktop project
        if ($globalTrimmedProps.Count -gt 0 -and ($projText -notmatch '(?i)<\s*PublishTrimmed\s*>\s*false\s*<\s*/\s*PublishTrimmed\s*>')) {
            Add-ReleaseFinding -RuleId 'REL001' -Severity 'Critical' -Category 'UnsafeDesktopTrimming' `
                -FilePath $globalTrimmedProps[0].FullName -LineNumber 1 -Snippet '<PublishTrimmed>true</PublishTrimmed>' `
                -Message "Directory.Build.props enables PublishTrimmed=true globally, impacting WinForms/WPF project '$($proj.Name)'." `
                -Recommendation 'Remove global PublishTrimmed=true or exclude WinForms/WPF projects explicitly.'
        }
    }

    # Check REL005: ASP.NET Core Web project missing health checks
    $isWebSdk = $projText -match '(?i)Sdk\s*=\s*"Microsoft\.NET\.Sdk\.Web"'
    if ($isWebSdk) {
        $webCodeFiles = @(
            $allFiles | Where-Object {
                (@('.cs', '.vb') -contains $_.Extension.ToLowerInvariant()) -and
                ($_.FullName.StartsWith($projDir + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase))
            }
        )

        $hasHealthCheck = $false
        foreach ($cf in $webCodeFiles) {
            try {
                $codeText = [System.IO.File]::ReadAllText($cf.FullName)
                if ($codeText -match '\b(AddHealthChecks|MapHealthChecks|UseHealthChecks)\s*\(') {
                    $hasHealthCheck = $true
                    break
                }
            } catch {
                continue
            }
        }

        if (-not $hasHealthCheck) {
            Add-ReleaseFinding -RuleId 'REL005' -Severity 'Medium' -Category 'MissingHealthProbes' `
                -FilePath $proj.FullName -LineNumber 1 -Snippet 'Sdk="Microsoft.NET.Sdk.Web"' `
                -Message "ASP.NET Core web project '$($proj.Name)' has no AddHealthChecks / MapHealthChecks endpoints wired." `
                -Recommendation 'Register AddHealthChecks() and map separate /health/live (process-only) and /health/ready (DB/dependency) endpoints for zero-downtime deployment verification.'
        }
    }
}

# 2. Check REL002: Database.Migrate() / MigrateAsync() inside startup files
$startupFiles = @(
    $allFiles | Where-Object {
        (@('.cs', '.vb') -contains $_.Extension.ToLowerInvariant()) -and
        ($_.Name -match '(?i)^(Program|Startup|Global\.asax)\.(cs|vb)$')
    }
)

foreach ($sf in $startupFiles) {
    $ext = $sf.Extension.ToLowerInvariant()
    $lines = @()
    try { $lines = [System.IO.File]::ReadAllLines($sf.FullName) } catch { continue }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $trimmed = $line.Trim()
        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
        if (($ext -eq '.cs') -and $trimmed.StartsWith('//')) { continue }
        if (($ext -eq '.vb') -and ($trimmed.StartsWith("'") -or $trimmed.StartsWith('REM ', [System.StringComparison]::OrdinalIgnoreCase))) { continue }

        if ($line -match '\bDatabase\s*\.\s*Migrate(Async)?\s*\(') {
            Add-ReleaseFinding -RuleId 'REL002' -Severity 'Critical' -Category 'StartupDatabaseMigration' `
                -FilePath $sf.FullName -LineNumber ($i + 1) -Snippet $line `
                -Message 'Automatic Database.Migrate() inside application startup causes multi-instance DDL race conditions, startup timeout crash loops, and excessive runtime DB privileges.' `
                -Recommendation 'Remove Database.Migrate() from startup and execute an EF Core Migration Bundle (dotnet ef migrations bundle) or idempotent SQL script in CI/CD prior to traffic switch.'
        }
    }
}

# 3. Check REL004: Hardcoded localhost / 127.0.0.1 in Production config files
$prodConfigFiles = @(
    $allFiles | Where-Object {
        ($_.Name -ieq 'appsettings.Production.json') -or ($_.Name -ieq 'Web.Release.config')
    }
)

foreach ($pcf in $prodConfigFiles) {
    $lines = @()
    try { $lines = [System.IO.File]::ReadAllLines($pcf.FullName) } catch { continue }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line -match '(?i)\b(localhost|127\.0\.0\.1)\b') {
            Add-ReleaseFinding -RuleId 'REL004' -Severity 'High' -Category 'LocalhostInProductionConfig' `
                -FilePath $pcf.FullName -LineNumber ($i + 1) -Snippet $line `
                -Message "Hardcoded localhost/127.0.0.1 endpoint detected in production configuration file '$($pcf.Name)'." `
                -Recommendation 'Replace localhost URLs/hosts in production config with environment-injected variables or verified production hostnames, and validate options via ValidateOnStart().'
        }
    }
}

$totalPenalty = 0
foreach ($f in $findings) {
    $totalPenalty += $f.Penalty
}
$readinessScore = [Math]::Max(0, 100 - $totalPenalty)

$sortedFindings = @(
    $findings | Sort-Object -Property SeverityOrder, File, Line | ForEach-Object {
        [ordered]@{
            RuleId         = $_.RuleId
            Severity       = $_.Severity
            Penalty        = $_.Penalty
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

$blockerCount = $critCount + $highCount
$warningCount = $medCount + $lowCount

$report = [ordered]@{
    Auditor          = 'Test-ReleaseReadiness'
    TimestampUtc     = (Get-Date).ToUniversalTime().ToString('o')
    TargetPath       = $resolvedTarget
    ProjectsAudited  = $projectFiles.Count
    ReadinessScore   = $readinessScore
    ReleaseReady     = ($blockerCount -eq 0)
    BlockerCount     = $blockerCount
    WarningCount     = $warningCount
    Summary          = [ordered]@{
        Critical = $critCount
        High     = $highCount
        Medium   = $medCount
        Low      = $lowCount
        Total    = $sortedFindings.Count
    }
    Findings         = $sortedFindings
}

$json = $report | ConvertTo-Json -Depth 6
if (-not [string]::IsNullOrWhiteSpace($OutputJsonPath)) {
    [System.IO.File]::WriteAllText($OutputJsonPath, $json, [System.Text.Encoding]::UTF8)
}

Write-Output $json
