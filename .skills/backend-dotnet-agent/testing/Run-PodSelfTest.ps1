<#
.SYNOPSIS
    Self-test harness for Pod 03 (backend-dotnet-agent) verifying Test-BackendAntiPatterns.ps1 across C# and VB.NET fixtures.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$podRoot = Split-Path -Parent $PSScriptRoot
$scannerScript = Join-Path $podRoot 'scripts\Test-BackendAntiPatterns.ps1'

if (-not (Test-Path -LiteralPath $scannerScript)) {
    Write-Error "Scanner script not found at: $scannerScript"
    exit 1
}

$tempDir = Join-Path $PSScriptRoot ("_tmp_selftest_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

try {
    $badCsPath = Join-Path $tempDir 'BadBackendSample.cs'
    $badVbPath = Join-Path $tempDir 'BadWorkerSample.vb'
    $goodCsPath = Join-Path $tempDir 'GoodBackendSample.cs'
    $goodVbPath = Join-Path $tempDir 'GoodWorkerSample.vb'

    $badCs = @'
using System;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

public sealed class BadSyncWorker(OrderDbContext dbContext) : BackgroundService
{
    protected override async Task ExecuteAsync(System.Threading.CancellationToken stoppingToken)
    {
        await Task.Yield();
    }
}

[ApiController]
[Route("api/orders")]
public sealed class BadOrdersController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateOrder(CreateOrderDto dto)
    {
        try
        {
            using var client = new HttpClient();
            var body = client.GetStringAsync("https://example.com/rates").Result;
            await Task.Delay(10);
            return Ok(body);
        }
        catch (Exception ex)
        {
        }
        return Ok();
    }
}
'@

    $badVb = @'
Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Net.Http
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.Extensions.Hosting

Public Class BadVbRelayWorker
    Inherits BackgroundService

    Public Sub New(repo As IInvoiceRepository)
    End Sub

    Protected Overrides Async Function ExecuteAsync(stoppingToken As CancellationToken) As Task
        Try
            Dim client As New HttpClient()
            client.GetStringAsync("https://example.com").Wait()
            Await Task.Delay(10, stoppingToken)
        Catch ex As Exception
        End Try
    End Function
End Class
'@

    $goodCs = @'
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class GoodOutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<GoodOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await Task.Delay(100, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Worker iteration failed.");
            }
        }
    }
}

[ApiController]
[Route("api/v1/orders")]
public sealed class GoodOrdersController(IHttpClientFactory httpClientFactory) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<Results<Ok<string>, NotFound>> GetOrder(Guid id, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("Rates");
        var payload = await client.GetStringAsync($"https://example.com/orders/{id}", ct);
        return TypedResults.Ok(payload);
    }
}
'@

    $goodVb = @'
Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.Extensions.DependencyInjection
Imports Microsoft.Extensions.Hosting
Imports Microsoft.Extensions.Logging

Public NotInheritable Class GoodVbWorker
    Inherits BackgroundService

    Private ReadOnly _scopeFactory As IServiceScopeFactory
    Private ReadOnly _logger As ILogger(Of GoodVbWorker)

    Public Sub New(scopeFactory As IServiceScopeFactory, logger As ILogger(Of GoodVbWorker))
        _scopeFactory = scopeFactory
        _logger = logger
    End Sub

    Protected Overrides Async Function ExecuteAsync(stoppingToken As CancellationToken) As Task
        Try
            Using scope = _scopeFactory.CreateScope()
                Await Task.Delay(50, stoppingToken)
            End Using
        Catch ex As OperationCanceledException When stoppingToken.IsCancellationRequested
            Return
        Catch ex As Exception
            _logger.LogError(ex, "VB worker error")
        End Try
    End Function
End Class
'@

    [System.IO.File]::WriteAllText($badCsPath, $badCs)
    [System.IO.File]::WriteAllText($badVbPath, $badVb)
    [System.IO.File]::WriteAllText($goodCsPath, $goodCs)
    [System.IO.File]::WriteAllText($goodVbPath, $goodVb)

    # 1. Verify bad C# fixture catches all expected rules
    $badCsJson = & $scannerScript -Path $badCsPath | Out-String
    $badCsReport = $badCsJson | ConvertFrom-Json
    $badCsRules = @($badCsReport.issues | ForEach-Object { $_.rule })

    foreach ($expectedRule in @(
        'CaptiveScopedInBackgroundService',
        'HttpClientSocketExhaustion',
        'SyncOverAsync',
        'MissingCancellationTokenOnEndpoint',
        'SwallowedGenericException'
    )) {
        if ($badCsRules -notcontains $expectedRule) {
            throw "Expected rule '$expectedRule' was NOT detected in BadBackendSample.cs. Detected: $($badCsRules -join ', ')"
        }
    }

    # 2. Verify bad VB.NET fixture catches VB anti-patterns
    $badVbJson = & $scannerScript -Path $badVbPath | Out-String
    $badVbReport = $badVbJson | ConvertFrom-Json
    $badVbRules = @($badVbReport.issues | ForEach-Object { $_.rule })

    foreach ($expectedVbRule in @(
        'CaptiveScopedInBackgroundService',
        'HttpClientSocketExhaustion',
        'SyncOverAsync',
        'SwallowedGenericException'
    )) {
        if ($badVbRules -notcontains $expectedVbRule) {
            throw "Expected VB rule '$expectedVbRule' was NOT detected in BadWorkerSample.vb. Detected: $($badVbRules -join ', ')"
        }
    }

    # 3. Verify clean C# and VB.NET fixtures pass with 0 issues
    $goodCsReport = (& $scannerScript -Path $goodCsPath | Out-String) | ConvertFrom-Json
    if (-not $goodCsReport.passed -or $goodCsReport.issueCount -ne 0) {
        throw "Expected GoodBackendSample.cs to pass with 0 issues, but got $($goodCsReport.issueCount): $($goodCsReport.issues | ConvertTo-Json -Compress)"
    }

    $goodVbReport = (& $scannerScript -Path $goodVbPath | Out-String) | ConvertFrom-Json
    if (-not $goodVbReport.passed -or $goodVbReport.issueCount -ne 0) {
        throw "Expected GoodWorkerSample.vb to pass with 0 issues, but got $($goodVbReport.issueCount): $($goodVbReport.issues | ConvertTo-Json -Compress)"
    }

    Write-Output ([PSCustomObject]@{
        pod             = 'backend-dotnet-agent'
        status          = 'PASSED'
        badCsDetections = $badCsReport.issueCount
        badVbDetections = $badVbReport.issueCount
        goodCsIssues    = $goodCsReport.issueCount
        goodVbIssues    = $goodVbReport.issueCount
    } | ConvertTo-Json -Depth 4)
    exit 0
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
