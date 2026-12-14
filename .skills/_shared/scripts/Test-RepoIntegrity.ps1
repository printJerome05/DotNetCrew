<#
.SYNOPSIS
    Deterministic repository integrity, routing regression, portability, and installer smoke test.
.DESCRIPTION
    Verifies four invariants across DotNetCrew (run locally or in CI):
      1. Pod Inventory Parity : .skills/ pods == routing.json == orchestrator.md == README.md
      2. Routing Regression   : Resolve-Pods.ps1 routes every single pod deterministically
      3. Portability Guard    : Zero hardcoded personal paths (C:\Users\..., /Users/...) in tracked files
      4. Installer Smoke Test : Install-DotNetCrew.ps1 -Mode Repo copies expected files safely & protects AGENTS.md
#>
[CmdletBinding()]
param(
    [Parameter()]
    [string]$RepoRoot = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $RepoRoot) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
} else {
    $RepoRoot = (Resolve-Path -LiteralPath $RepoRoot).Path
}

$failures = New-Object System.Collections.Generic.List[string]

Write-Host "=== 1. Pod Inventory & Documentation Parity ==="
$skillsDir = Join-Path $RepoRoot ".skills"
$diskPods = @(
    Get-ChildItem -LiteralPath $skillsDir -Directory |
    Where-Object { $_.Name -ne "_shared" -and -not $_.Name.StartsWith(".") } |
    Select-Object -ExpandProperty Name |
    Sort-Object
)

$routingPath = Join-Path $skillsDir "_shared\routing.json"
$routing = Get-Content -LiteralPath $routingPath -Raw -Encoding UTF8 | ConvertFrom-Json
$routingPods = @($routing.pods | Select-Object -ExpandProperty name | Sort-Object)

$missingInRouting = @($diskPods | Where-Object { $_ -notin $routingPods })
$extraInRouting   = @($routingPods | Where-Object { $_ -notin $diskPods })
if ($missingInRouting.Count -gt 0) { $failures.Add("Pods missing from routing.json: $($missingInRouting -join ', ')") }
if ($extraInRouting.Count -gt 0)   { $failures.Add("Unknown pods in routing.json: $($extraInRouting -join ', ')") }

$orchestratorText = Get-Content -LiteralPath (Join-Path $RepoRoot "orchestrator.md") -Raw -Encoding UTF8
$readmeText       = Get-Content -LiteralPath (Join-Path $RepoRoot "README.md") -Raw -Encoding UTF8

foreach ($pod in $diskPods) {
    if ($orchestratorText -notmatch [regex]::Escape($pod)) {
        $failures.Add("Pod '$pod' is missing from orchestrator.md")
    }
    if ($readmeText -notmatch [regex]::Escape($pod)) {
        $failures.Add("Pod '$pod' is missing from README.md")
    }
}
Write-Host "Checked $($diskPods.Count) pods across .skills/, routing.json, orchestrator.md, and README.md."

Write-Host "=== 2. Resolve-Pods.ps1 Routing Regression (All $($diskPods.Count) Pods) ==="
$resolver = Join-Path $skillsDir "_shared\scripts\Resolve-Pods.ps1"
$routingCases = @{
    "dotnet-orchestrator"        = "Plan a greenfield multi-project architecture with ADR and vertical slice design"
    "vbnet-csharp-modernizer"    = "Migrate legacy .NET Framework 4.8 VB.NET Option Strict WithEvents code"
    "backend-dotnet-agent"       = "Build an ASP.NET Core Web API with Minimal API ProblemDetails and BackgroundService"
    "winforms-desktop-agent"     = "Fix High-DPI PerMonitorV2 layout in Form.cs and DataGridView BindingSource"
    "web-frontend-agent"         = "Update Blazor .razor component and Razor .cshtml view with Tailwind CSS"
    "data-persistence-agent"     = "Optimize EF Core DbContext migration and Dapper SQL Server N+1 queries"
    "debugger-diagnostics-agent" = "Investigate UI deadlock freeze and ObjectDisposedException memory leak"
    "qa-testing-agent"           = "Add xUnit integration tests with WebApplicationFactory and Testcontainers"
    "security-auditor-agent"     = "Run OWASP security audit for SQL injection, XSS, CSRF, and IDOR"
    "devops-release-agent"       = "Configure GitHub Actions CI/CD, Dockerfile, IIS, and Velopack publish"
    "reporting-printing-agent"   = "Generate QuestPDF invoice and ClosedXML export to Excel plus RDLC report"
    "performance-profiler-agent" = "Run BenchmarkDotNet profiling and dotnet-trace to cut GC pressure and LOH allocations"
    "ai-integration-agent"        = "Wire Microsoft.Extensions.AI IChatClient with Ollama and MCP C# SDK server"
    "ui-designer-agent"           = "Redesign Fluent 2 dark mode design tokens with WCAG contrast for WinUI 3 and Avalonia"
    "docs-architecture-presenter" = "Document the system structure with a Mermaid flowchart, Draw.io diagram, and PowerPoint presentation deck"
    "deployment-infra-agent"      = "Deploy ASP.NET Core API to Azure App Service with Bicep, Nginx reverse proxy, Windows Server rollback, and smoke test"
}

foreach ($pod in $diskPods) {
    if (-not $routingCases.ContainsKey($pod)) {
        $failures.Add("No routing regression test case defined for pod '$pod' in Test-RepoIntegrity.ps1")
        continue
    }
    $prompt = $routingCases[$pod]
    $jsonOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $resolver -Prompt $prompt | Out-String
    if ($LASTEXITCODE -ne 0) {
        $failures.Add("Resolve-Pods.ps1 exited $LASTEXITCODE for pod '$pod'")
        continue
    }
    $parsed = $jsonOut | ConvertFrom-Json
    if ($parsed.assignedPods -notcontains $pod) {
        $failures.Add("Resolve-Pods.ps1 did not assign '$pod' for prompt: $prompt (got: $($parsed.assignedPods -join ', '))")
    }
}
Write-Host "Verified deterministic routing for all $($diskPods.Count) pods."

Write-Host "=== 3. Hardcoded Local Path & Portability Guard ==="
$trackedFiles = @(& git -C $RepoRoot ls-files 2>$null)
$pathPattern = '(?i)([A-Z]:\\Users\\[^\\/\s"`''<>]+\\|/Users/[^/\s"`''<>]+/|C# Agents)'
foreach ($rel in $trackedFiles) {
    if ($rel -match '(?i)(Test-RepoIntegrity\.ps1|docs[\\/]|LICENSE|NOTICE|\.(png|jpg|gif|ico|pdf|zip))$') { continue }
    $full = Join-Path $RepoRoot $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
    $hits = @(Select-String -LiteralPath $full -Pattern $pathPattern -ErrorAction SilentlyContinue)
    foreach ($hit in $hits) {
        $failures.Add("Hardcoded local path in ${rel}:$($hit.LineNumber): $($hit.Line.Trim())")
    }
}
Write-Host "Scanned $($trackedFiles.Count) tracked files for hardcoded machine paths."

Write-Host "=== 4. Install-DotNetCrew.ps1 -Mode Repo Smoke Test ==="
$installer = Join-Path $RepoRoot "Install-DotNetCrew.ps1"
$smokeDir = Join-Path ([System.IO.Path]::GetTempPath()) ("dotnetcrew-smoke-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
try {
    New-Item -ItemType Directory -Path $smokeDir -Force | Out-Null
    # Seed a custom AGENTS.md to verify non-destructive protection
    Set-Content -LiteralPath (Join-Path $smokeDir "AGENTS.md") -Value "# Existing Team Rules" -Encoding UTF8

    & powershell -NoProfile -ExecutionPolicy Bypass -File $installer -Mode Repo -TargetRepo $smokeDir | Out-Null
    if ($LASTEXITCODE -ne 0) {
        $failures.Add("Install-DotNetCrew.ps1 -Mode Repo failed with exit code $LASTEXITCODE")
    } else {
        $expectedPaths = @(
            "AGENTS.md",
            "AGENTS.dotnetcrew.md",
            "orchestrator.md",
            "Invoke-DotNetCrew.ps1",
            "agents\security-auditor.md",
            "agents\architecture-analyst.md",
            ".agents\hooks.json",
            ".skills\LICENSE",
            ".skills\NOTICE",
            ".skills\_shared\routing.json"
        )
        foreach ($ep in $expectedPaths) {
            if (-not (Test-Path -LiteralPath (Join-Path $smokeDir $ep))) {
                $failures.Add("Installer smoke test missing expected file: $ep")
            }
        }
        if (Test-Path -LiteralPath (Join-Path $smokeDir ".skills\skill-creator")) {
            $failures.Add("Installer smoke test unexpectedly copied skill-creator")
        }
        if (Test-Path -LiteralPath (Join-Path $smokeDir ".skills\_shared\memory\solution-profile.json")) {
            $failures.Add("Installer smoke test leaked local solution-profile.json")
        }
        $preserved = Get-Content -LiteralPath (Join-Path $smokeDir "AGENTS.md") -Raw
        if ($preserved -notmatch 'Existing Team Rules') {
            $failures.Add("Installer overwrote existing non-DotNetCrew AGENTS.md without -Force")
        }
    }
} finally {
    if (Test-Path -LiteralPath $smokeDir) {
        Remove-Item -LiteralPath $smokeDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
Write-Host "Completed installer smoke test."

Write-Host "=== 5. Frontmatter Token-Budget & Zero-Token CLI Guard ==="
$totalFmChars = 0
foreach ($pod in $diskPods) {
    $skillRaw = Get-Content -LiteralPath (Join-Path $skillsDir "$pod\SKILL.md") -Raw -Encoding UTF8
    if ($skillRaw -match '(?s)^---\r?\n(.*?)\r?\n---') {
        $totalFmChars += $Matches[1].Length
    }
}
if ($totalFmChars -gt 10500) {
    $failures.Add("Total SKILL.md frontmatter size ($totalFmChars chars) exceeds token-saver budget (10500 chars). Keep descriptions concise.")
}
$cliScript = Join-Path $RepoRoot "Invoke-DotNetCrew.ps1"
if (-not (Test-Path -LiteralPath $cliScript -PathType Leaf)) {
    $failures.Add("Zero-token CLI missing: Invoke-DotNetCrew.ps1")
} else {
    $cliSmoke = & powershell -NoProfile -ExecutionPolicy Bypass -File $cliScript smoke -BaseUrl "https://api.example.com" -DryRun | Out-String
    if ($LASTEXITCODE -ne 0 -or $cliSmoke -notmatch '"verdict":\s*"PASS"') {
        $failures.Add("Invoke-DotNetCrew.ps1 smoke -DryRun failed")
    }
}
Write-Host "Verified frontmatter token budget ($totalFmChars / 10500 chars) and Invoke-DotNetCrew.ps1."

if ($failures.Count -gt 0) {
    Write-Host "`n[FAIL] Repository integrity checks found $($failures.Count) issue(s):" -ForegroundColor Red
    foreach ($f in $failures) {
        Write-Host "  - $f" -ForegroundColor Red
    }
    exit 1
}

Write-Host "`n[PASS] All DotNetCrew repository integrity checks passed ($($diskPods.Count) pods verified)." -ForegroundColor Green
exit 0
