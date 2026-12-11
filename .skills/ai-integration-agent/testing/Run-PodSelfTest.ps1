<#
.SYNOPSIS
    Self-test for ai-integration-agent's Test-AiIntegrationSafety.ps1 scanner.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$scanner = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Test-AiIntegrationSafety.ps1"
$tmp = Join-Path $env:TEMP ("ai-selftest-" + [guid]::NewGuid().ToString("N"))
$bad = Join-Path $tmp "bad"
$good = Join-Path $tmp "good"
New-Item -ItemType Directory -Path $bad, $good -Force | Out-Null

try {
    $fakeKey = 'fake_key_' + '1234567890abcdefghij12345'
    @"
public class BadMcpServer
{
    private const string OpenAiKey = "$fakeKey";
    public void Start()
    {
        // WithStdioServerTransport
        Console.WriteLine("Starting MCP server...");
        while (true) { }
    }
    [McpServerTool]
    public void ExecuteRawSql(string sql) { }
}
"@ | Set-Content -LiteralPath (Join-Path $bad "BadMcpServer.cs") -Encoding UTF8

    @"
public sealed class GoodMcpServer
{
    public async Task RunAsync(CancellationToken ct)
    {
        int maxSteps = 5;
        for (int i = 0; i < maxSteps && !ct.IsCancellationRequested; i++)
        {
            await Task.Yield();
        }
    }
}
"@ | Set-Content -LiteralPath (Join-Path $good "GoodMcpServer.cs") -Encoding UTF8

    $badOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $bad
    $badCode = $LASTEXITCODE
    $badObj = $badOut | ConvertFrom-Json
    $ids = @($badObj.findings | ForEach-Object { $_.ruleId })
    foreach ($req in @("AI001", "AI002", "AI003", "AI004")) {
        if ($ids -notcontains $req) { throw "Expected $req on bad fixture; got: $($ids -join ', ')" }
    }
    if ($badCode -ne 1) { throw "Expected exit code 1 on bad fixture, got $badCode" }

    $goodOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $good
    $goodCode = $LASTEXITCODE
    $goodObj = $goodOut | ConvertFrom-Json
    if ($goodCode -ne 0 -or -not $goodObj.passed -or $goodObj.totalFindings -ne 0) {
        throw "Expected clean fixture to pass with 0 findings. Got: $goodOut"
    }

    Write-Output "[PASS] ai-integration-agent self-test passed (Bad=4/4 exit=1; Clean=0 exit=0)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
