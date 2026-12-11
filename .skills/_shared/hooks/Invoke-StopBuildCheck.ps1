<#
.SYNOPSIS
    Antigravity Stop hook: nudges the agent to run a build/quality gate if C#/VB.NET files
    were modified in the workspace without a recent build check. Bounded by continuationActive
    so it can never cause an infinite loop.
#>
$ErrorActionPreference = "SilentlyContinue"
$rawIn = [Console]::In.ReadToEnd()
if (-not $rawIn) {
    Write-Output '{"decision":"allow"}'
    exit 0
}

try {
    $payload = $rawIn | ConvertFrom-Json
    # Prevent infinite continuation loops and respect user cancels / errors
    if ([bool]$payload.continuationActive -or ([string]$payload.terminationReason -ne "NO_TOOL_CALL")) {
        Write-Output '{"decision":"allow"}'
        exit 0
    }

    $repoDir = if ($payload.cwd) { [string]$payload.cwd } elseif ($payload.workspacePaths -and $payload.workspacePaths.Count -gt 0) { [string]$payload.workspacePaths[0] } else { "" }
    if (-not $repoDir -or -not (Test-Path -LiteralPath (Join-Path $repoDir ".git"))) {
        Write-Output '{"decision":"allow"}'
        exit 0
    }

    # Check if there are modified C#/VB.NET application files outside .skills/
    $changedDotNet = @(& git -C $repoDir status --porcelain 2>$null | Where-Object {
        $_ -match '\.(cs|vb|csproj|vbproj)$' -and $_ -notmatch '(\.skills/|dotnet-skills-eval-workspace/)'
    })
    if ($changedDotNet.Count -eq 0) {
        Write-Output '{"decision":"allow"}'
        exit 0
    }

    # Check recent transcript tail to see if a build/analyzer gate already ran
    $builtRecently = $false
    if ($payload.transcriptPath -and (Test-Path -LiteralPath $payload.transcriptPath)) {
        $tail = (Get-Content -LiteralPath $payload.transcriptPath -Tail 40 -ErrorAction SilentlyContinue) -join "`n"
        if ($tail -match '(?i)(dotnet\s+(build|test)|msbuild\.exe|Invoke-DotNetQualityGate|Invoke-AnalyzerGate)') {
            $builtRecently = $true
        }
    }

    if (-not $builtRecently) {
        @{
            decision = "continue"
            reason   = "Modified C#/VB.NET files detected ($($changedDotNet.Count) file(s)) without a build check. Run .skills/_shared/scripts/Invoke-DotNetQualityGate.ps1 or Invoke-AnalyzerGate.ps1 before finishing."
        } | ConvertTo-Json -Compress
        exit 0
    }
} catch {
    # Fail open cleanly
}

Write-Output '{"decision":"allow"}'
exit 0
