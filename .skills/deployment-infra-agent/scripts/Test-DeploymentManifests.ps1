<#
.SYNOPSIS
    Static Deployment Manifest & Infrastructure Security/Readiness Auditor (PowerShell 5.1+).
.DESCRIPTION
    Scans Docker Compose, Kubernetes YAML, Bicep, Terraform, Nginx/Caddy configs, and deployment
    scripts for 5 production deployment blockers:
      - DEP001 (Critical): Container running as root (runAsUser: 0 / USER root) or missing readiness/healthcheck
      - DEP002 (Critical): Hardcoded plaintext password/secret/API key inside deployment manifests
      - DEP003 (High)    : Mutable ':latest' image tag in container deployment specs
      - DEP004 (High)    : Missing resource limits or restart policy in container manifests
      - DEP005 (Medium)  : Reverse proxy config missing X-Forwarded-Proto or TLS redirect
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .skills/deployment-infra-agent/scripts/Test-DeploymentManifests.ps1 -Path "./deploy"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Path,

    [Parameter()]
    [switch]$FailOnFindings
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target path not found: $Path"
}

$root = (Resolve-Path -LiteralPath $Path).Path
$excludeRegex = '[\\/](\.git|bin|obj|node_modules|packages|\.vs)[\\/]'
$targetPatterns = @('*.yml', '*.yaml', '*.bicep', '*.tf', '*.conf', 'Caddyfile', 'Dockerfile*', '*deploy*.ps1', '*deploy*.sh')

$files = New-Object System.Collections.Generic.List[System.IO.FileInfo]
if (Test-Path -LiteralPath $root -PathType Leaf) {
    $files.Add((Get-Item -LiteralPath $root))
} else {
    foreach ($pat in $targetPatterns) {
        Get-ChildItem -LiteralPath $root -Recurse -File -Filter $pat -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch $excludeRegex } |
            ForEach-Object {
                if (-not ($files | Where-Object { $_.FullName -eq $_.FullName })) { }
                $files.Add($_)
            }
    }
    $unique = $files | Sort-Object FullName -Unique
    $files = New-Object System.Collections.Generic.List[System.IO.FileInfo]
    foreach ($u in $unique) { $files.Add($u) }
}

$findings = New-Object System.Collections.Generic.List[object]

function Add-Finding([string]$RuleId, [string]$Severity, [string]$File, [string]$Message) {
    $findings.Add([PSCustomObject]@{
        ruleId   = $RuleId
        severity = $Severity
        file     = $File
        message  = $Message
    })
}

foreach ($f in $files) {
    $raw = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    if (-not $raw) { continue }
    $rel = if ($f.FullName.StartsWith($root) -and $f.FullName.Length -gt $root.Length) {
        ($f.FullName.Substring($root.Length).TrimStart('\', '/') -replace '\\', '/')
    } else { $f.Name }

    $nameLower = $f.Name.ToLowerInvariant()
    $isCompose = $nameLower -match 'docker-compose|compose\.ya?ml'
    $isK8s     = ($f.Extension -in @('.yml', '.yaml')) -and ($raw -match '(?m)^kind:\s*(Deployment|StatefulSet|DaemonSet)\b')
    $isNginx   = $nameLower -match 'nginx.*\.conf$|\.conf$' -and ($raw -match 'proxy_pass\s+')

    # DEP002: Hardcoded plaintext secrets in manifests/scripts
    $secretRegexes = @(
        '(?im)(Password|Pwd|ApiKey|SecretKey|ClientSecret|SA_PASSWORD|POSTGRES_PASSWORD|JWT_SECRET)\s*[:=]\s*["'']?(?!\$\{|\$\(|<|changeme|placeholder|REPLACE_ME)[A-Za-z0-9!@#$%^&*_\-]{8,}["'']?',
        '(?i)Server=[^;\r\n]+;[^"\r\n]*(Password|Pwd)=(?!\$\{|\$\(|<)[^;\s"''\r\n]{6,}'
    )
    foreach ($sr in $secretRegexes) {
        if ($raw -match $sr) {
            Add-Finding "DEP002" "Critical" $rel "Potential hardcoded secret or database password in deployment manifest; inject via Key Vault, secretKeyRef, or runtime environment secret."
            break
        }
    }

    # DEP001: Root user or missing health/readiness probe
    if ($isK8s) {
        if ($raw -match '(?m)runAsUser:\s*0\b' -or $raw -match '(?m)runAsNonRoot:\s*false\b') {
            Add-Finding "DEP001" "Critical" $rel "Kubernetes workload runs as root (runAsUser: 0 or runAsNonRoot: false)."
        }
        if ($raw -notmatch '(?m)readinessProbe:') {
            Add-Finding "DEP001" "Critical" $rel "Kubernetes workload missing readinessProbe (/health/ready)."
        }
    }
    if ($isCompose) {
        if ($raw -match '(?m)^\s*user:\s*["'']?(root|0(:0)?)["'']?\s*$') {
            Add-Finding "DEP001" "Critical" $rel "Docker Compose service explicitly runs as root."
        }
        if ($raw -notmatch '(?m)^\s*healthcheck:') {
            Add-Finding "DEP001" "Critical" $rel "Docker Compose deployment missing healthcheck definition."
        }
    }

    # DEP003: Mutable ':latest' image tag
    if (($isCompose -or $isK8s) -and ($raw -match '(?m)^\s*image:\s*[^\s#]+:latest\b')) {
        Add-Finding "DEP003" "High" $rel "Mutable ':latest' container image tag breaks deterministic rollback; pin an immutable version tag or SHA256 digest."
    }

    # DEP004: Missing resource limits or restart policy
    if ($isK8s -and ($raw -notmatch '(?m)^\s*limits:')) {
        Add-Finding "DEP004" "High" $rel "Kubernetes workload missing CPU/memory resource limits."
    }
    if ($isCompose) {
        if ($raw -notmatch '(?m)^\s*(mem_limit:|limits:)') {
            Add-Finding "DEP004" "High" $rel "Docker Compose service missing memory/CPU limits (mem_limit or deploy.resources.limits)."
        }
        if ($raw -notmatch '(?m)^\s*restart:') {
            Add-Finding "DEP004" "High" $rel "Docker Compose service missing explicit restart policy (e.g., unless-stopped)."
        }
    }

    # DEP005: Reverse proxy missing X-Forwarded-Proto or TLS
    if ($isNginx) {
        if ($raw -notmatch '(?i)X-Forwarded-Proto') {
            Add-Finding "DEP005" "Medium" $rel "Nginx reverse proxy passes traffic without setting X-Forwarded-Proto (breaks ASP.NET Core HTTPS/OAuth redirect URLs)."
        }
        if ($raw -notmatch '(?i)(ssl_certificate|return\s+301\s+https://)') {
            Add-Finding "DEP005" "Medium" $rel "Nginx reverse proxy config has no TLS certificate or HTTPS redirect."
        }
    }
}

$score = 100
foreach ($fd in $findings) {
    switch ($fd.severity) {
        "Critical" { $score -= 30 }
        "High"     { $score -= 15 }
        "Medium"   { $score -= 10 }
    }
}
if ($score -lt 0) { $score = 0 }

$verdict = if (@($findings | Where-Object { $_.severity -eq "Critical" }).Count -gt 0) {
    "BLOCKED"
} elseif ($findings.Count -gt 0) {
    "READY_WITH_WARNINGS"
} else {
    "READY"
}

$result = [ordered]@{
    scannedPath    = $root
    filesScanned   = $files.Count
    readinessScore = $score
    verdict        = $verdict
    findingCount   = $findings.Count
    passed         = ($findings.Count -eq 0)
    findings       = $findings.ToArray()
}

Write-Output ($result | ConvertTo-Json -Depth 6)
if ($FailOnFindings -and $findings.Count -gt 0) { exit 1 }
exit 0
