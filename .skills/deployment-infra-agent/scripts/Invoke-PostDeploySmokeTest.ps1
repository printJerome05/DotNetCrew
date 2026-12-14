<#
.SYNOPSIS
    Post-Deploy Smoke Verification Gate for .NET Web/API and Windows Service Rollouts.
.DESCRIPTION
    Verifies deployed services immediately after cutover and returns a deterministic JSON verdict:
      - Checks Liveness (/health/live) & Readiness (/health/ready) HTTP 200 within latency budget
      - Verifies core HTTP security headers (X-Content-Type-Options, Strict-Transport-Security on HTTPS)
      - Optionally validates local Windows Service Running status (-ServiceName)
      - Supports -DryRun to validate configuration and emit planned checks without making network calls
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .skills/deployment-infra-agent/scripts/Invoke-PostDeploySmokeTest.ps1 -BaseUrl "https://api.example.com"
    powershell -NoProfile -ExecutionPolicy Bypass -File .skills/deployment-infra-agent/scripts/Invoke-PostDeploySmokeTest.ps1 -BaseUrl "https://api.example.com" -DryRun
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BaseUrl,

    [Parameter()]
    [string]$LivenessPath = "/health/live",

    [Parameter()]
    [string]$ReadinessPath = "/health/ready",

    [Parameter()]
    [int]$TimeoutSeconds = 10,

    [Parameter()]
    [int]$MaxLatencyMs = 2000,

    [Parameter()]
    [string]$ServiceName = "",

    [Parameter()]
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$cleanBase = $BaseUrl.TrimEnd('/')
if ($cleanBase -notmatch '^https?://') {
    throw "BaseUrl must start with http:// or https:// (got: $BaseUrl)"
}

$liveUrl  = "$cleanBase$LivenessPath"
$readyUrl = "$cleanBase$ReadinessPath"
$isHttps  = $cleanBase.StartsWith("https://", [System.StringComparison]::OrdinalIgnoreCase)

if ($DryRun) {
    $plan = [PSCustomObject]@{
        mode       = "DryRun"
        verdict    = "PASS"
        passed     = $true
        baseUrl    = $cleanBase
        isHttps    = $isHttps
        checks     = @(
            "GET $liveUrl (expect HTTP 200 <= ${MaxLatencyMs}ms)",
            "GET $readyUrl (expect HTTP 200 <= ${MaxLatencyMs}ms)",
            "Verify security headers (X-Content-Type-Options" + $(if ($isHttps) { ", Strict-Transport-Security" } else { "" }) + ")"
        ) + $(if ($ServiceName) { @("Verify Windows Service '$ServiceName' is Running") } else { @() })
    }
    Write-Output ($plan | ConvertTo-Json -Depth 5)
    exit 0
}

$results = New-Object System.Collections.Generic.List[object]
$failed = $false

function Test-Endpoint([string]$Label, [string]$Url) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $resp = Invoke-WebRequest -Uri $Url -Method Get -TimeoutSec $TimeoutSeconds -UseBasicParsing -ErrorAction Stop
        $sw.Stop()
        $ok = ($resp.StatusCode -eq 200) -and ($sw.ElapsedMilliseconds -le $MaxLatencyMs)
        return [PSCustomObject]@{
            check      = $Label
            url        = $Url
            statusCode = [int]$resp.StatusCode
            latencyMs  = [int]$sw.ElapsedMilliseconds
            passed     = $ok
            headers    = $resp.Headers
            error      = ""
        }
    } catch {
        $sw.Stop()
        return [PSCustomObject]@{
            check      = $Label
            url        = $Url
            statusCode = 0
            latencyMs  = [int]$sw.ElapsedMilliseconds
            passed     = $false
            headers    = @{}
            error      = $_.Exception.Message
        }
    }
}

$liveRes  = Test-Endpoint "liveness" $liveUrl
$readyRes = Test-Endpoint "readiness" $readyUrl

if (-not $liveRes.passed -or -not $readyRes.passed) { $failed = $true }
$results.Add([PSCustomObject]@{ check = $liveRes.check; statusCode = $liveRes.statusCode; latencyMs = $liveRes.latencyMs; passed = $liveRes.passed; error = $liveRes.error })
$results.Add([PSCustomObject]@{ check = $readyRes.check; statusCode = $readyRes.statusCode; latencyMs = $readyRes.latencyMs; passed = $readyRes.passed; error = $readyRes.error })

if ($readyRes.passed) {
    $hasNoSniff = $readyRes.headers.ContainsKey("X-Content-Type-Options")
    $hasHsts    = (-not $isHttps) -or $readyRes.headers.ContainsKey("Strict-Transport-Security")
    $hdrOk = $hasNoSniff -and $hasHsts
    $results.Add([PSCustomObject]@{
        check   = "security-headers"
        passed  = $hdrOk
        details = "X-Content-Type-Options=$hasNoSniff; HSTS=$hasHsts"
    })
}

if ($ServiceName) {
    try {
        $svc = Get-Service -Name $ServiceName -ErrorAction Stop
        $svcOk = ($svc.Status -eq 'Running')
        if (-not $svcOk) { $failed = $true }
        $results.Add([PSCustomObject]@{ check = "windows-service:$ServiceName"; passed = $svcOk; status = [string]$svc.Status })
    } catch {
        $failed = $true
        $results.Add([PSCustomObject]@{ check = "windows-service:$ServiceName"; passed = $false; error = $_.Exception.Message })
    }
}

$summary = [ordered]@{
    mode      = "Live"
    baseUrl   = $cleanBase
    verdict   = if ($failed) { "ROLLBACK_RECOMMENDED" } else { "PASS" }
    passed    = (-not $failed)
    checkedAt = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    results   = $results.ToArray()
}

Write-Output ($summary | ConvertTo-Json -Depth 6)
if ($failed) { exit 1 }
exit 0
