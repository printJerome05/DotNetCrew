<#
.SYNOPSIS
    Deterministic safety scanner for .NET AI / LLM / MCP integrations (C# & VB.NET).
.DESCRIPTION
    Flags:
    - AI001: Hardcoded OpenAI / Anthropic / Gemini / Azure AI API keys in source or config
    - AI002: Console.WriteLine / Console.Write inside an MCP stdio server project (corrupts JSON-RPC stdout)
    - AI003: Dangerous raw SQL execution exposed directly as an [McpServerTool] or AIFunction
    - AI004: Unbounded while(true) / Do While True agent loop without a step limit or CancellationToken check
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Path = (Get-Location).Path
)

$ErrorActionPreference = "Stop"
$resolved = (Resolve-Path -LiteralPath $Path).Path
$excludePattern = '\\(\.git|\.vs|bin|obj|node_modules|\.skills|packages)\\'

$files = if (Test-Path -LiteralPath $resolved -PathType Leaf) {
    @(Get-Item -LiteralPath $resolved)
} else {
    @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -in @('.cs', '.vb', '.json') -and $_.FullName -notmatch $excludePattern })
}

$findings = @()
function Add-Finding([string]$Id, [string]$Sev, [string]$File, [int]$Line, [string]$Msg) {
    $script:findings += [PSCustomObject]@{ ruleId = $Id; severity = $Sev; file = $File; line = $Line; message = $Msg }
}

foreach ($f in $files) {
    $raw = Get-Content -LiteralPath $f.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $raw) { continue }
    $lines = Get-Content -LiteralPath $f.FullName -ErrorAction SilentlyContinue
    $isStdioMcp = ($raw -match 'WithStdioServerTransport')

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i].Trim()
        if ($l.StartsWith("//") -or $l.StartsWith("'")) { continue }
        $ln = $i + 1

        if ($l -match '(?i)(ApiKey|OpenAiKey|GeminiApiKey|AnthropicKey)\s*[:=]\s*"[A-Za-z0-9_\-]{20,}"') {
            Add-Finding "AI001" "Critical" $f.FullName $ln "Potential hardcoded LLM API key detected; load via IConfiguration/User Secrets/Key Vault."
        }
        if ($isStdioMcp -and $l -match '\bConsole\.Write(Line)?\s*\(') {
            Add-Finding "AI002" "High" $f.FullName $ln "Console.Write/WriteLine inside a stdio MCP server corrupts JSON-RPC stdout; log strictly to stderr."
        }
        if ($l -match '\[McpServerTool' -and $raw -match '(?i)(ExecuteRawSql|RunArbitrarySql|FromSqlRaw\s*\(\s*sql)') {
            Add-Finding "AI003" "Critical" $f.FullName $ln "Raw arbitrary SQL execution appears exposed to an MCP tool; restrict to parameterized domain tools."
        }
        if ($l -match '(?i)^\s*(while\s*\(\s*true\s*\)|Do\s+While\s+True\b)' -and $raw -notmatch '(?i)(CancellationToken|IsCancellationRequested|maxIterations|maxSteps)') {
            Add-Finding "AI004" "High" $f.FullName $ln "Unbounded infinite agent loop without CancellationToken or max-step guard."
        }
    }
}

$blocking = @($findings | Where-Object { $_.severity -in @("Critical", "High") }).Count
[PSCustomObject]@{
    scannedPath   = $resolved
    filesScanned  = $files.Count
    totalFindings = $findings.Count
    blockingCount = $blocking
    passed        = ($blocking -eq 0)
    findings      = $findings
} | ConvertTo-Json -Depth 5

if ($blocking -gt 0) { exit 1 }
exit 0
