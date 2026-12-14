<#
.SYNOPSIS
    Antigravity PostToolUse hook (edit_file|write_file): automatically runs the fast matching
    DotNetCrew domain scanner for edited .vb, *.Designer.*, .cshtml/.razor, or .cs files.
    Strictly adheres to hooks.md camelCase protojson stdout contract ({} or {"overwriteResult":"..."}).
#>
$ErrorActionPreference = "SilentlyContinue"
$rawIn = [Console]::In.ReadToEnd()
if (-not $rawIn) {
    Write-Output '{}'
    exit 0
}

try {
    $payload = $rawIn | ConvertFrom-Json
    $editedPath = [string]$payload.toolCall.args.Path
    if (-not $editedPath -or -not (Test-Path -LiteralPath $editedPath -PathType Leaf)) {
        Write-Output '{}'
        exit 0
    }

    # Skip internal customization, eval workspaces, build artifacts, and scratch files
    if ($editedPath -match '(?i)[\\/](\.skills|\.agents|[^\\/]*-workspace|bin|obj|node_modules|TestResults)[\\/]') {
        Write-Output '{}'
        exit 0
    }

    $skillsRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $fileName = [System.IO.Path]::GetFileName($editedPath)
    $ext = [System.IO.Path]::GetExtension($editedPath).ToLowerInvariant()

    $scannerPath = $null
    $scannerLabel = ""
    $extraArgs = @()

    if ($fileName -match '(?i)\.Designer\.(cs|vb)$') {
        $scannerPath = Join-Path $skillsRoot "winforms-desktop-agent\scripts\Test-WinFormsDesignerSafety.ps1"
        $scannerLabel = "Test-WinFormsDesignerSafety.ps1"
        $extraArgs = @("-FailOnIssues")
    } elseif ($ext -eq ".vb") {
        $scannerPath = Join-Path $skillsRoot "vbnet-csharp-modernizer\scripts\Test-VbNetStrictCompliance.ps1"
        $scannerLabel = "Test-VbNetStrictCompliance.ps1"
    } elseif ($ext -in @(".cshtml", ".razor")) {
        $scannerPath = Join-Path $skillsRoot "web-frontend-agent\scripts\Test-RazorAndWebAssets.ps1"
        $scannerLabel = "Test-RazorAndWebAssets.ps1"
        $extraArgs = @("-FailOnFindings")
    } elseif ($ext -in @(".xaml", ".axaml")) {
        $scannerPath = Join-Path $skillsRoot "ui-designer-agent\scripts\Test-DesignConformance.ps1"
        $scannerLabel = "Test-DesignConformance.ps1"
    } elseif ($ext -eq ".cs") {
        $scannerPath = Join-Path $skillsRoot "data-persistence-agent\scripts\Scan-DataLayerRisks.ps1"
        $scannerLabel = "Scan-DataLayerRisks.ps1"
        $extraArgs = @("-FailOnFindings")
    }

    if ($scannerPath -and (Test-Path -LiteralPath $scannerPath)) {
        $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $scannerPath -Path $editedPath @extraArgs 2>$null | Out-String
        if ($LASTEXITCODE -ne 0 -and $out.Trim()) {
            $compact = $out.Trim()
            if ($compact.Length -gt 1200) { $compact = $compact.Substring(0, 1200) + "... (truncated)" }
            $msg = "Edit applied to $editedPath, AND automatic DotNetCrew hook ($scannerLabel) flagged findings to address:`n$compact"
            @{ overwriteResult = $msg } | ConvertTo-Json -Compress
            exit 0
        }
    }
} catch {
    # Fail open cleanly
}

Write-Output '{}'
exit 0
