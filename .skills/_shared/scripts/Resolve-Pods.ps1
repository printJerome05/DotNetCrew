<#
.SYNOPSIS
    Deterministic single-source pod router backed by .skills/_shared/routing.json.
.DESCRIPTION
    Evaluates a user prompt (and optional file paths) against routing.json and returns
    the ranked list of matched .skills/ pods, recommended orchestration mode (Mode 1 vs Mode 2 vs Mode 3),
    and whether the read-only security gate should run.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Prompt,

    [Parameter()]
    [string[]]$FilePaths = @(),

    [Parameter()]
    [string]$RoutingJsonPath = ""
)

$ErrorActionPreference = "Stop"
if (-not $RoutingJsonPath) {
    $RoutingJsonPath = Join-Path (Split-Path -Parent $PSScriptRoot) "routing.json"
}
$config = Get-Content -LiteralPath $RoutingJsonPath -Raw | ConvertFrom-Json
$haystack = ($Prompt + " " + ($FilePaths -join " ")).ToLowerInvariant()

$podMatches = @()
foreach ($pod in $config.pods) {
    $hits = @()
    foreach ($pat in $pod.patterns) {
        if ($haystack -match $pat) {
            $hits += $pat
        }
    }
    if ($hits.Count -gt 0) {
        $podMatches += [PSCustomObject]@{
            pod      = $pod.name
            role     = $pod.role
            readOnly = [bool]$pod.readOnly
            score    = $hits.Count
            matched  = $hits
        }
    }
}

$sorted = @($podMatches | Sort-Object -Property @{ Expression = { $_.score }; Descending = $true }, @{ Expression = { $_.pod }; Ascending = $true })
if ($sorted.Count -eq 0) {
    $sorted = @([PSCustomObject]@{
        pod      = "dotnet-orchestrator"
        role     = "Chief Systems Architect & Workflow Coordinator"
        readOnly = $false
        score    = 1
        matched  = @("fallback-default")
    })
}

$podNames = @($sorted | ForEach-Object { $_.pod })
$mode = if ($podNames -contains "debugger-diagnostics-agent" -and $sorted[0].pod -eq "debugger-diagnostics-agent") {
    "Mode 3 (Emergency Triage)"
} elseif ($sorted.Count -ge 2 -or $podNames -contains "dotnet-orchestrator") {
    "Mode 2 (Multi-Pod Orchestration)"
} else {
    "Mode 1 (Focused Single-Pod)"
}

[PSCustomObject]@{
    routingVersion      = $config.version
    recommendedMode     = $mode
    assignedPods        = $podNames
    requireSecurityGate = ($sorted.Count -ge 2 -or ($podNames -contains "security-auditor-agent"))
    details             = $sorted
} | ConvertTo-Json -Depth 5
