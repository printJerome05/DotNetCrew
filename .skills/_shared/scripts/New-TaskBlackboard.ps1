<#
.SYNOPSIS
    Per-Task Blackboard Manager: creates isolated .skills/_shared/blackboard/<yyyyMMdd-slug>/
    folders with an active.json pointer and supports archiving finished tasks cleanly.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$TaskSlug = "",

    [Parameter()]
    [string]$GoalSummary = "",

    [Parameter()]
    [switch]$ArchiveActive,

    [Parameter()]
    [string]$BlackboardRoot = ""
)

$ErrorActionPreference = "Stop"
if (-not $BlackboardRoot) {
    $BlackboardRoot = Join-Path (Split-Path -Parent $PSScriptRoot) "blackboard"
}
if (-not (Test-Path -LiteralPath $BlackboardRoot)) {
    New-Item -ItemType Directory -Path $BlackboardRoot -Force | Out-Null
}
$activeFile = Join-Path $BlackboardRoot "active.json"
$archiveRoot = Join-Path $BlackboardRoot "archive"

if ($ArchiveActive) {
    if (-not (Test-Path -LiteralPath $activeFile)) {
        [PSCustomObject]@{ status = "no_active_task" } | ConvertTo-Json
        exit 0
    }
    $active = Get-Content -LiteralPath $activeFile -Raw | ConvertFrom-Json
    $srcDir = Join-Path $BlackboardRoot $active.folder
    if (Test-Path -LiteralPath $srcDir) {
        New-Item -ItemType Directory -Path $archiveRoot -Force | Out-Null
        $destDir = Join-Path $archiveRoot $active.folder
        if (Test-Path -LiteralPath $destDir) {
            $destDir = Join-Path $archiveRoot ($active.folder + "-" + (Get-Date -Format "HHmmss"))
        }
        Move-Item -LiteralPath $srcDir -Destination $destDir
    }
    Remove-Item -LiteralPath $activeFile -Force
    [PSCustomObject]@{ status = "archived"; archivedTo = $destDir } | ConvertTo-Json
    exit 0
}

if (-not $TaskSlug) {
    throw "Specify -TaskSlug (e.g. 'invoice-partial-payments') or -ArchiveActive."
}

$cleanSlug = ($TaskSlug.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-')
$folderName = "$(Get-Date -Format 'yyyyMMdd')-$cleanSlug"
$taskDir = Join-Path $BlackboardRoot $folderName
if (Test-Path -LiteralPath $taskDir) {
    $folderName = "$(Get-Date -Format 'yyyyMMdd-HHmmss')-$cleanSlug"
    $taskDir = Join-Path $BlackboardRoot $folderName
}
New-Item -ItemType Directory -Path $taskDir -Force | Out-Null

$goalBody = if ($GoalSummary) { $GoalSummary } else { "_(fill in request summary & acceptance criteria)_" }
Set-Content -LiteralPath (Join-Path $taskDir "01-goal.md") -Value "# Active Goal ($folderName)`n`n- **Request Summary:** $goalBody`n- **Target Languages & TFMs:** _(pending recon)_`n- **Acceptance Criteria:** _(pending)_`n" -Encoding UTF8
Set-Content -LiteralPath (Join-Path $taskDir "02-plan.md") -Value "# Execution Plan & Assigned Pods ($folderName)`n`n| Slice | Assigned Pod | Target Projects / Files | Status |`n| :--- | :--- | :--- | :--- |`n" -Encoding UTF8
Set-Content -LiteralPath (Join-Path $taskDir "03-contracts.md") -Value "# Shared Cross-Pod Contracts ($folderName)`n`n## Database & Entity Contracts`n_(none yet)_`n`n## API / Service / Presenter Signatures`n_(none yet)_`n" -Encoding UTF8
Set-Content -LiteralPath (Join-Path $taskDir "04-reviews.md") -Value "# Adversarial Verification & Audit Log ($folderName)`n`n- **Build & Analyzer Gate:** _(pending)_`n- **Automated Tests:** _(pending)_`n- **Read-Only Security Audit:** _(pending)_`n" -Encoding UTF8

$pointer = [PSCustomObject]@{
    folder    = $folderName
    path      = $taskDir
    createdAt = (Get-Date).ToString("o")
    goal      = $GoalSummary
}
Set-Content -LiteralPath $activeFile -Value ($pointer | ConvertTo-Json -Depth 4) -Encoding UTF8
$pointer | ConvertTo-Json -Depth 4
