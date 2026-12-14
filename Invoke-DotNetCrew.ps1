<#
.SYNOPSIS
    DotNetCrew Zero-Token Deterministic CLI (0 LLM Tokens, 0 API Cost).
.DESCRIPTION
    Executes DotNetCrew's deterministic routing, system extraction, diagram/PowerPoint generation,
    multi-domain static auditing, and post-deploy smoke verification completely offline without
    invoking any cloud or local LLM.

    Commands:
      route   -Prompt "<text>"                              -> Deterministic pod routing JSON
      inspect -Path "<dir>" [-OutFile "<file.json>"]        -> Full .NET system-map.json
      docs    -Path "<dir>" [-OutDir "<dir>"] [-Title "..."]-> Mermaid + Draw.io + PPTX + HTML deck
      audit   -Path "<dir>" [-OutFile "<file>"] [-Format Json|Markdown] -> Unified 12-scanner audit
      smoke   -BaseUrl "https://..." [-ServiceName "..."] [-DryRun]     -> Post-deploy smoke test
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 audit -Path "D:\Projects\MyErp"
    powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 docs -Path "D:\Projects\MyErp" -OutDir ".\out" -Title "MyERP Architecture"
    powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 route -Prompt "Fix WinForms freeze and audit SQL injection"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet("route", "inspect", "docs", "audit", "smoke")]
    [string]$Command,

    [Parameter()]
    [string]$Path = ".",

    [Parameter()]
    [string]$Prompt = "",

    [Parameter()]
    [string]$OutDir = "",

    [Parameter()]
    [string]$OutFile = "",

    [Parameter()]
    [string]$Title = "",

    [Parameter()]
    [string]$BaseUrl = "",

    [Parameter()]
    [string]$ServiceName = "",

    [Parameter()]
    [ValidateSet("Json", "Markdown")]
    [string]$Format = "Json",

    [Parameter()]
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot  = $PSScriptRoot
$skillsDir = Join-Path $repoRoot ".skills"

switch ($Command) {
    "route" {
        if (-not $Prompt) { throw "Command 'route' requires -Prompt '<text>'." }
        $resolver = Join-Path $skillsDir "_shared\scripts\Resolve-Pods.ps1"
        & powershell -NoProfile -ExecutionPolicy Bypass -File $resolver -Prompt $Prompt
        exit $LASTEXITCODE
    }

    "inspect" {
        $extractor = Join-Path $skillsDir "docs-architecture-presenter\scripts\Extract-DotNetSystemMap.ps1"
        if ($OutFile) {
            & powershell -NoProfile -ExecutionPolicy Bypass -File $extractor -Path $Path -OutFile $OutFile
        } else {
            & powershell -NoProfile -ExecutionPolicy Bypass -File $extractor -Path $Path
        }
        exit $LASTEXITCODE
    }

    "docs" {
        $resolvedTarget = (Resolve-Path -LiteralPath $Path).Path
        $destDir = if ($OutDir) { $OutDir } else { Join-Path $skillsDir "docs-architecture-presenter\scratch\generated-docs" }
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null

        $mapPath   = Join-Path $destDir "system-map.json"
        $extractor = Join-Path $skillsDir "docs-architecture-presenter\scripts\Extract-DotNetSystemMap.ps1"
        $diagramer = Join-Path $skillsDir "docs-architecture-presenter\scripts\New-ArchitectureDiagrams.ps1"
        $deckPy    = Join-Path $skillsDir "docs-architecture-presenter\scripts\Build-ArchitectureDeck.py"

        & powershell -NoProfile -ExecutionPolicy Bypass -File $extractor -Path $resolvedTarget -OutFile $mapPath | Out-Null
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        & powershell -NoProfile -ExecutionPolicy Bypass -File $diagramer -MapPath $mapPath -OutDir $destDir | Out-Null
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        $deckTitle = if ($Title) { $Title } else { "$(Split-Path -Leaf $resolvedTarget) System Architecture" }
        $env:PYTHONUTF8 = "1"
        $deckOut = & python $deckPy --map $mapPath --out-dir $destDir --title $deckTitle | Out-String
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Build-ArchitectureDeck.py failed: $deckOut"
            exit $LASTEXITCODE
        }
        $deckInfo = $deckOut | ConvertFrom-Json

        $result = [ordered]@{
            command         = "docs"
            tokensUsed      = 0
            targetPath      = $resolvedTarget
            outputDirectory = (Resolve-Path -LiteralPath $destDir).Path
            artifacts       = [ordered]@{
                systemMap       = $mapPath
                mermaidDiagrams = Join-Path $destDir "architecture-diagrams.md"
                drawioDiagram   = Join-Path $destDir "architecture-map.drawio"
                htmlDeck        = $deckInfo.htmlDeck
                pptxDeck        = $deckInfo.pptxDeck
                pptxGenerated   = [bool]$deckInfo.pptxGenerated
            }
        }
        Write-Output ($result | ConvertTo-Json -Depth 6)
        exit 0
    }

    "smoke" {
        if (-not $BaseUrl) { throw "Command 'smoke' requires -BaseUrl 'https://...'." }
        $smoke = Join-Path $skillsDir "deployment-infra-agent\scripts\Invoke-PostDeploySmokeTest.ps1"
        $argsList = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $smoke, "-BaseUrl", $BaseUrl)
        if ($ServiceName) { $argsList += @("-ServiceName", $ServiceName) }
        if ($DryRun)      { $argsList += "-DryRun" }
        & powershell @argsList
        exit $LASTEXITCODE
    }

    "audit" {
        $resolvedTarget = (Resolve-Path -LiteralPath $Path).Path
        $scanners = @(
            @{ name = "security";    script = "security-auditor-agent\scripts\Invoke-DotNetSecurityScan.ps1";  param = "-TargetPath" },
            @{ name = "winforms";    script = "winforms-desktop-agent\scripts\Test-WinFormsDesignerSafety.ps1"; param = "-Path" },
            @{ name = "vbnet";       script = "vbnet-csharp-modernizer\scripts\Test-VbNetStrictCompliance.ps1"; param = "-Path" },
            @{ name = "data";        script = "data-persistence-agent\scripts\Scan-DataLayerRisks.ps1";         param = "-Path" },
            @{ name = "backend";     script = "backend-dotnet-agent\scripts\Test-BackendAntiPatterns.ps1";      param = "-Path" },
            @{ name = "web";         script = "web-frontend-agent\scripts\Test-RazorAndWebAssets.ps1";          param = "-Path" },
            @{ name = "design";      script = "ui-designer-agent\scripts\Test-DesignConformance.ps1";           param = "-Path" },
            @{ name = "reporting";   script = "reporting-printing-agent\scripts\Test-ReportingAntiPatterns.ps1";param = "-Path" },
            @{ name = "performance"; script = "performance-profiler-agent\scripts\Scan-PerformanceHotspots.ps1";param = "-Path" },
            @{ name = "ai";          script = "ai-integration-agent\scripts\Test-AiIntegrationSafety.ps1";      param = "-Path" },
            @{ name = "release";     script = "devops-release-agent\scripts\Test-ReleaseReadiness.ps1";         param = "-TargetPath" },
            @{ name = "deployment";  script = "deployment-infra-agent\scripts\Test-DeploymentManifests.ps1";    param = "-Path" }
        )

        $reports = New-Object System.Collections.Generic.List[object]
        $totalFindings = 0
        $failedScanners = 0

        foreach ($sc in $scanners) {
            $scriptPath = Join-Path $skillsDir $sc.script
            if (-not (Test-Path -LiteralPath $scriptPath -PathType Leaf)) { continue }

            $rawOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath $sc.param $resolvedTarget 2>$null | Out-String
            $code = $LASTEXITCODE
            $parsed = $null
            $count = 0
            $sample = @()

            $trimmed = $rawOut.Trim()
            if ($trimmed -and ($trimmed.StartsWith("{") -or $trimmed.StartsWith("["))) {
                try {
                    $parsed = $trimmed | ConvertFrom-Json
                    if ($parsed.PSObject.Properties['findingCount'])     { $count = [int]$parsed.findingCount }
                    elseif ($parsed.PSObject.Properties['totalFindings']){ $count = [int]$parsed.totalFindings }
                    elseif ($parsed.PSObject.Properties['issueCount'])   { $count = [int]$parsed.issueCount }
                    elseif ($parsed.PSObject.Properties['findings'])     { $count = @($parsed.findings).Count }
                    elseif ($parsed.PSObject.Properties['issues'])       { $count = @($parsed.issues).Count }

                    if ($parsed.PSObject.Properties['findings'] -and @($parsed.findings).Count -gt 0) {
                        $sample = @($parsed.findings | Select-Object -First 5)
                    } elseif ($parsed.PSObject.Properties['issues'] -and @($parsed.issues).Count -gt 0) {
                        $sample = @($parsed.issues | Select-Object -First 5)
                    }
                } catch {}
            }

            if ($count -gt 0 -or $code -ne 0) { $failedScanners++ }
            $totalFindings += $count

            $reports.Add([ordered]@{
                scanner      = $sc.name
                exitCode     = $code
                findingCount = $count
                passed       = ($count -eq 0 -and $code -eq 0)
                topFindings  = $sample
            })
        }

        $auditSummary = [ordered]@{
            command        = "audit"
            tokensUsed     = 0
            scannedPath    = $resolvedTarget
            scannersRun    = $reports.Count
            scannersWithFindings = $failedScanners
            totalFindings  = $totalFindings
            passed         = ($totalFindings -eq 0 -and $failedScanners -eq 0)
            results        = $reports.ToArray()
        }

        if ($Format -eq "Markdown") {
            $bt = [char]96
            $sb = New-Object System.Text.StringBuilder
            [void]$sb.AppendLine("# DotNetCrew Zero-Token Audit Report")
            [void]$sb.AppendLine("")
            [void]$sb.AppendLine("- **Target:** ${bt}${resolvedTarget}${bt}")
            [void]$sb.AppendLine("- **LLM Tokens Used:** ${bt}0${bt}")
            [void]$sb.AppendLine("- **Scanners Executed:** $($reports.Count)")
            [void]$sb.AppendLine("- **Total Findings:** **$totalFindings**")
            [void]$sb.AppendLine("")
            [void]$sb.AppendLine("| Scanner | Status | Findings |")
            [void]$sb.AppendLine("| :--- | :---: | :---: |")
            foreach ($r in $reports) {
                $st = if ($r.passed) { "PASS" } else { "FLAGGED" }
                [void]$sb.AppendLine("| ${bt}$($r.scanner)${bt} | $st | $($r.findingCount) |")
            }
            $outputText = $sb.ToString()
        } else {
            $outputText = ($auditSummary | ConvertTo-Json -Depth 7)
        }

        if ($OutFile) {
            $parent = Split-Path -Parent $OutFile
            if ($parent -and -not (Test-Path -LiteralPath $parent)) {
                New-Item -ItemType Directory -Path $parent -Force | Out-Null
            }
            Set-Content -LiteralPath $OutFile -Value $outputText -Encoding UTF8
        }
        Write-Output $outputText
        if ($totalFindings -gt 0) { exit 1 }
        exit 0
    }
}
