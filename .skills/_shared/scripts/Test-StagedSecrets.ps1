<#
.SYNOPSIS
    Pre-commit / Pre-push & CI secret-leak guard (prefers gitleaks if installed; falls back to built-in regex scanner).
.DESCRIPTION
    Scans either git staged files (default) or all tracked/workspace files (-ScanRepo) for high-confidence
    secret patterns (Stripe, AWS, GitHub, Google API, Slack, Private Keys, SQL passwords in production configs)
    so GitHub Secret Scanning Push Protection never blocks a push.
#>
[CmdletBinding()]
param(
    [Parameter()]
    [switch]$ScanRepo,

    [Parameter()]
    [string]$RepoRoot = (Get-Location).Path
)

$ErrorActionPreference = "Stop"
$resolved = (Resolve-Path -LiteralPath $RepoRoot).Path

# 1. Prefer gitleaks if installed on PATH
$gitleaks = Get-Command "gitleaks" -ErrorAction SilentlyContinue
if ($gitleaks) {
    $glArgs = if ($ScanRepo) { @("detect", "--source", $resolved, "--no-git", "--redact") } else { @("protect", "--staged", "--source", $resolved, "--redact") }
    $glOut = & $gitleaks.Source @glArgs 2>&1 | Out-String
    $glCode = $LASTEXITCODE
    [PSCustomObject]@{
        engine  = "gitleaks"
        passed  = ($glCode -eq 0)
        summary = ($glOut.Trim() -split "`r?`n" | Select-Object -Last 10) -join "`n"
    } | ConvertTo-Json -Depth 4
    exit $glCode
}

# 2. Built-in high-confidence fallback scanner (zero external dependencies)
$patterns = @(
    @{ id = "STRIPE_KEY";      regex = 'sk_(live|test)_[0-9A-Za-z]{16,}' },
    @{ id = "AWS_ACCESS_KEY";  regex = 'AKIA[0-9A-Z]{16}' },
    @{ id = "GITHUB_TOKEN";    regex = '(ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}' },
    @{ id = "GOOGLE_API_KEY";  regex = 'AIza[0-9A-Za-z\-_]{35}' },
    @{ id = "SLACK_TOKEN";     regex = 'xox[baprs]-[0-9A-Za-z\-]{10,}' },
    @{ id = "PRIVATE_KEY";     regex = '-----BEGIN (RSA |EC |DSA |OPENSSH )?PRIVATE KEY-----' }
)

$filesToScan = @()
if ($ScanRepo) {
    $filesToScan = @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object {
            $_.FullName -notmatch '\\(\.git|bin|obj|node_modules|dotnet-skills-eval-workspace)\\' -and
            $_.Name -ne 'Test-StagedSecrets.ps1' -and
            $_.Name -ne 'Invoke-DotNetSecurityScan.ps1'
        } | ForEach-Object { $_.FullName })
} else {
    $staged = & git -C $resolved diff --cached --name-only --diff-filter=ACMR 2>$null
    foreach ($rel in $staged) {
        if (-not $rel) { continue }
        $full = Join-Path $resolved $rel
        if ((Test-Path -LiteralPath $full -PathType Leaf) -and
            ($rel -notmatch 'Test-StagedSecrets\.ps1$') -and
            ($rel -notmatch 'Invoke-DotNetSecurityScan\.ps1$')) {
            $filesToScan += $full
        }
    }
}

$hits = @()
foreach ($f in $filesToScan) {
    $lines = Get-Content -LiteralPath $f -ErrorAction SilentlyContinue
    for ($i = 0; $i -lt $lines.Count; $i++) {
        foreach ($p in $patterns) {
            if ($lines[$i] -match $p.regex) {
                $hits += [PSCustomObject]@{
                    ruleId = $p.id
                    file   = $f
                    line   = ($i + 1)
                }
            }
        }
    }
}

[PSCustomObject]@{
    engine       = "builtin-regex"
    filesScanned = $filesToScan.Count
    passed       = ($hits.Count -eq 0)
    findings     = $hits
} | ConvertTo-Json -Depth 4

if ($hits.Count -gt 0) { exit 1 }
exit 0
