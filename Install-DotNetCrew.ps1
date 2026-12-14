<#
.SYNOPSIS
    Installs DotNetCrew globally as an Antigravity Plugin (~/.gemini/config/plugins/dotnet-crew)
    OR copies a self-contained workspace setup into any target C# / VB.NET repository.
.DESCRIPTION
    Supports -DryRun to preview changes without writing files, and preserves any existing
    AGENTS.md in target repositories unless -Force is explicitly provided.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Global
    powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Repo -TargetRepo "D:\Projects\MyERP"
    powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Repo -TargetRepo "D:\Projects\MyERP" -DryRun
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Global", "Repo")]
    [string]$Mode,

    [Parameter()]
    [string]$TargetRepo = "",

    [Parameter()]
    [switch]$Force,

    [Parameter()]
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$sourceRoot = $PSScriptRoot

$excludedDirs = @('__pycache__', '.git', 'bin', 'obj', 'node_modules', 'skill-creator')
$excludedFiles = @('solution-profile.json', 'active.json', 'metrics.jsonl', '.hook_state.json')

function Invoke-SafeCopyFile([string]$Src, [string]$Dst) {
    if (-not (Test-Path -LiteralPath $Src -PathType Leaf)) { return }
    if ($DryRun) {
        Write-Host "[DryRun] Copy $Src -> $Dst"
        return
    }
    $parent = Split-Path -Parent $Dst
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    Copy-Item -LiteralPath $Src -Destination $Dst -Force
}

function Copy-FilteredTree([string]$Src, [string]$Dst) {
    if (-not (Test-Path -LiteralPath $Src -PathType Container)) { return }
    if (-not $DryRun) {
        New-Item -ItemType Directory -Path $Dst -Force | Out-Null
    }
    Get-ChildItem -LiteralPath $Src -Force | ForEach-Object {
        if ($_.PSIsContainer) {
            if ($_.Name -in $excludedDirs -or $_.Name -like '*-workspace' -or $_.Name -eq 'archive') { return }
            $target = Join-Path $Dst $_.Name
            Copy-FilteredTree $_.FullName $target
        } else {
            if ($_.Name -in $excludedFiles -or $_.Extension -in @('.pyc', '.pyo', '.log')) { return }
            # Keep scratch directories clean (only README.md and .gitkeep)
            $parentName = Split-Path -Leaf (Split-Path -Parent $_.FullName)
            if ($parentName -eq 'scratch' -and $_.Name -notin @('README.md', '.gitkeep')) { return }
            $target = Join-Path $Dst $_.Name
            Invoke-SafeCopyFile $_.FullName $target
        }
    }
}

if ($Mode -eq "Global") {
    $pluginDir = Join-Path $HOME ".gemini\config\plugins\dotnet-crew"
    Write-Host "Installing DotNetCrew plugin to $pluginDir ..."
    if (-not $DryRun) {
        New-Item -ItemType Directory -Path $pluginDir, (Join-Path $pluginDir "rules"), (Join-Path $pluginDir "agents"), (Join-Path $pluginDir "skills") -Force | Out-Null
    }

    Invoke-SafeCopyFile (Join-Path $sourceRoot "plugin.json") (Join-Path $pluginDir "plugin.json")
    Invoke-SafeCopyFile (Join-Path $sourceRoot "README.md") (Join-Path $pluginDir "README.md")
    Invoke-SafeCopyFile (Join-Path $sourceRoot "LICENSE") (Join-Path $pluginDir "LICENSE")
    Invoke-SafeCopyFile (Join-Path $sourceRoot "NOTICE") (Join-Path $pluginDir "NOTICE")
    Invoke-SafeCopyFile (Join-Path $sourceRoot "mcp_config.json") (Join-Path $pluginDir "mcp_config.json")
    Invoke-SafeCopyFile (Join-Path $sourceRoot "AGENTS.md") (Join-Path $pluginDir "rules\AGENTS.md")
    Get-ChildItem -LiteralPath (Join-Path $sourceRoot "agents") -Filter "*.md" -File -ErrorAction SilentlyContinue | ForEach-Object {
        Invoke-SafeCopyFile $_.FullName (Join-Path $pluginDir ("agents\" + $_.Name))
    }

    # Copy all skill pods + _shared into plugin skills/ directory
    Get-ChildItem -LiteralPath (Join-Path $sourceRoot ".skills") -Directory | Where-Object { $_.Name -notin $excludedDirs } | ForEach-Object {
        Copy-FilteredTree $_.FullName (Join-Path $pluginDir ("skills\" + $_.Name))
    }

    # Write plugin-root hooks.json with paths relative to plugin root
    $pluginHooks = @{
        "dotnet-secret-guard" = @{
            "PreToolUse" = @(
                @{
                    "matcher" = "run_command"
                    "hooks"   = @(@{ "type" = "command"; "command" = 'powershell -NoProfile -ExecutionPolicy Bypass -File "./skills/_shared/hooks/Invoke-PreToolSecretGuard.ps1"'; "timeout" = 15 })
                }
            )
        }
        "dotnet-edit-scanner" = @{
            "PostToolUse" = @(
                @{
                    "matcher" = "edit_file|write_file"
                    "hooks"   = @(@{ "type" = "command"; "command" = 'powershell -NoProfile -ExecutionPolicy Bypass -File "./skills/_shared/hooks/Invoke-PostEditScanner.ps1"'; "timeout" = 15 })
                }
            )
        }
        "dotnet-stop-build-gate" = @{
            "Stop" = @(
                @{ "type" = "command"; "command" = 'powershell -NoProfile -ExecutionPolicy Bypass -File "./skills/_shared/hooks/Invoke-StopBuildCheck.ps1"'; "timeout" = 10 }
            )
        }
    }
    $hooksPath = Join-Path $pluginDir "hooks.json"
    if ($DryRun) {
        Write-Host "[DryRun] Write $hooksPath"
    } else {
        Set-Content -LiteralPath $hooksPath -Value ($pluginHooks | ConvertTo-Json -Depth 8) -Encoding UTF8
    }

    Write-Host "[OK] DotNetCrew installed globally at $pluginDir"
    Write-Host "     Manage in Antigravity Customizations: [dotnet-crew](customization://dotnet-crew)"
    exit 0
}

if (-not $TargetRepo -or -not (Test-Path -LiteralPath $TargetRepo -PathType Container)) {
    throw "For -Mode Repo, provide an existing directory via -TargetRepo."
}

$destRepo = (Resolve-Path -LiteralPath $TargetRepo).Path
Write-Host "Installing DotNetCrew workspace files into $destRepo ..."

# Protect an existing non-DotNetCrew AGENTS.md unless -Force is passed
$destAgentsMd = Join-Path $destRepo "AGENTS.md"
if ((Test-Path -LiteralPath $destAgentsMd -PathType Leaf) -and -not $Force) {
    $existingContent = Get-Content -LiteralPath $destAgentsMd -Raw -ErrorAction SilentlyContinue
    if ($existingContent -notmatch 'DotNetCrew|@orchestrator\.md') {
        $altAgentsMd = Join-Path $destRepo "AGENTS.dotnetcrew.md"
        Invoke-SafeCopyFile (Join-Path $sourceRoot "AGENTS.md") $altAgentsMd
        Write-Warning "Existing AGENTS.md detected in $destRepo. Wrote DotNetCrew rules to AGENTS.dotnetcrew.md (pass -Force to overwrite with backup)."
    } else {
        Invoke-SafeCopyFile (Join-Path $sourceRoot "AGENTS.md") $destAgentsMd
    }
} else {
    if ((Test-Path -LiteralPath $destAgentsMd -PathType Leaf) -and $Force -and -not $DryRun) {
        Copy-Item -LiteralPath $destAgentsMd -Destination (Join-Path $destRepo "AGENTS.md.bak") -Force
        Write-Host "[INFO] Backed up previous AGENTS.md to AGENTS.md.bak"
    }
    Invoke-SafeCopyFile (Join-Path $sourceRoot "AGENTS.md") $destAgentsMd
}

Invoke-SafeCopyFile (Join-Path $sourceRoot "orchestrator.md") (Join-Path $destRepo "orchestrator.md")
Invoke-SafeCopyFile (Join-Path $sourceRoot "Invoke-DotNetCrew.ps1") (Join-Path $destRepo "Invoke-DotNetCrew.ps1")
Invoke-SafeCopyFile (Join-Path $sourceRoot "LICENSE") (Join-Path $destRepo ".skills\LICENSE")
Invoke-SafeCopyFile (Join-Path $sourceRoot "NOTICE") (Join-Path $destRepo ".skills\NOTICE")
Get-ChildItem -LiteralPath (Join-Path $sourceRoot "agents") -Filter "*.md" -File -ErrorAction SilentlyContinue | ForEach-Object {
    Invoke-SafeCopyFile $_.FullName (Join-Path $destRepo ("agents\" + $_.Name))
}
Copy-FilteredTree (Join-Path $sourceRoot ".agents") (Join-Path $destRepo ".agents")
Copy-FilteredTree (Join-Path $sourceRoot ".skills") (Join-Path $destRepo ".skills")

Write-Host "[OK] DotNetCrew copied into $destRepo. Mention @orchestrator.md to start!"
exit 0
