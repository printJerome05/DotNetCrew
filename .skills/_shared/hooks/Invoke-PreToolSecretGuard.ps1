<#
.SYNOPSIS
    Antigravity PreToolUse hook (run_command): blocks git commit/push if staged files contain secrets.
    Strictly adheres to hooks.md camelCase protojson stdout contract.
#>
$ErrorActionPreference = "SilentlyContinue"
$rawIn = [Console]::In.ReadToEnd()
if (-not $rawIn) {
    Write-Output '{"decision":"allow"}'
    exit 0
}

try {
    $payload = $rawIn | ConvertFrom-Json
    $cmdLine = [string]$payload.toolCall.args.CommandLine
    if ($cmdLine -match '(?i)\bgit\s+(commit|push)\b') {
        $repoDir = if ($payload.cwd) { [string]$payload.cwd } elseif ($payload.workspacePaths -and $payload.workspacePaths.Count -gt 0) { [string]$payload.workspacePaths[0] } else { (Get-Location).Path }
        $scanner = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Test-StagedSecrets.ps1"
        if (Test-Path -LiteralPath $scanner) {
            $scanJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -RepoRoot $repoDir 2>$null | Out-String
            if ($LASTEXITCODE -ne 0) {
                $reason = "Blocked git commit/push: Test-StagedSecrets.ps1 detected potential secret(s). Scrub secrets or construct test fixtures dynamically. Details: $($scanJson.Trim())"
                @{ decision = "deny"; reason = $reason } | ConvertTo-Json -Compress
                exit 0
            }
        }
    }
} catch {
    # Fail open per workspace hook design on unexpected parse errors
}

Write-Output '{"decision":"allow"}'
exit 0
