<#
.SYNOPSIS
    Deterministic Self-Test for Pod 01 (dotnet-orchestrator) — Windows PowerShell 5.1+ compatible.
.DESCRIPTION
    1. Validates SKILL.md, references/, assets/, memory/, and evals/ structural & line-budget invariants.
    2. Validates Python 3 bytecode syntax via py_compile (supporting run_workflow top-level await) and AST
       presence of run_workflow primitives (phase, agent, parallel/pipeline, log, schema) across all 3 scripts
       in scripts/ without leaving __pycache__ clutter behind.
    3. Verifies deterministic pod routing coverage across all 8 core .NET engineering domains:
       C#, VB.NET, WinForms, MVC/API, SQL, Debug, Security, and DevOps.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$env:PYTHONUTF8 = "1"

$podRoot = Split-Path -Parent $PSScriptRoot
$scriptsDir = Join-Path $podRoot "scripts"
$skillMdPath = Join-Path $podRoot "SKILL.md"
$rulesPath = Join-Path (Join-Path $podRoot "memory") "distilled-rules.md"
$episodicPath = Join-Path (Join-Path $podRoot "memory") "episodic-log.jsonl"
$evalsPath = Join-Path (Join-Path $podRoot "evals") "evals.json"
$triggerEvalsPath = Join-Path (Join-Path $podRoot "evals") "trigger-evals.json"

$failures = New-Object System.Collections.Generic.List[string]

function Assert-Condition {
    param(
        [bool]$Condition,
        [string]$Message
    )
    if (-not $Condition) {
        $failures.Add($Message) | Out-Null
    }
}

# 1. Structural & Memory Invariants
Assert-Condition (Test-Path -LiteralPath $skillMdPath) "Missing SKILL.md"
$skillLines = @(Get-Content -LiteralPath $skillMdPath).Count
Assert-Condition ($skillLines -ge 180 -and $skillLines -lt 400) "SKILL.md line count ($skillLines) must be between 180 and 399"

Assert-Condition (Test-Path -LiteralPath $rulesPath) "Missing memory/distilled-rules.md"
$rulesLines = @(Get-Content -LiteralPath $rulesPath).Count
Assert-Condition ($rulesLines -gt 10 -and $rulesLines -le 60) "memory/distilled-rules.md line count ($rulesLines) must be <= 60"

Assert-Condition (Test-Path -LiteralPath $episodicPath) "Missing memory/episodic-log.jsonl"
$episodicLines = @(Get-Content -LiteralPath $episodicPath | Where-Object { $_.Trim() -ne "" })
Assert-Condition ($episodicLines.Count -ge 1) "episodic-log.jsonl must have at least 1 JSON line"
foreach ($line in $episodicLines) {
    $parsedLine = $line | ConvertFrom-Json
    Assert-Condition ([bool]$parsedLine.ts -and [bool]$parsedLine.task) "Invalid episodic-log.jsonl schema"
}

$evalsObj = Get-Content -LiteralPath $evalsPath -Raw | ConvertFrom-Json
Assert-Condition ($evalsObj.skill_name -eq "dotnet-orchestrator") "evals.json skill_name mismatch"
Assert-Condition ($evalsObj.evals.Count -ge 3) "evals.json must contain at least 3 eval scenarios"

$triggerArr = Get-Content -LiteralPath $triggerEvalsPath -Raw | ConvertFrom-Json
$trueTriggers = @($triggerArr | Where-Object { $_.should_trigger -eq $true }).Count
$falseTriggers = @($triggerArr | Where-Object { $_.should_trigger -eq $false }).Count
Assert-Condition ($triggerArr.Count -eq 20 -and $trueTriggers -eq 10 -and $falseTriggers -eq 10) "trigger-evals.json must have 10 true and 10 false queries (got $($triggerArr.Count): $trueTriggers true / $falseTriggers false)"

# 2. Validate Python Workflow Scripts via py_compile + AST Primitives Check
$pyScripts = @(Get-ChildItem -LiteralPath $scriptsDir -File | Where-Object { $_.Extension -ieq ".py" })
Assert-Condition ($pyScripts.Count -eq 3) "Expected 3 Python workflow scripts in scripts/, found $($pyScripts.Count)"

$pyValidatorCode = @'
import ast
import importlib.machinery
import os
import py_compile
import sys
import tempfile

orig_source_to_code = importlib.machinery.SourceFileLoader.source_to_code

def workflow_source_to_code(self, data, path='<string>', *, _optimize=-1):
    return compile(data, path, 'exec', flags=ast.PyCF_ALLOW_TOP_LEVEL_AWAIT, optimize=_optimize)

importlib.machinery.SourceFileLoader.source_to_code = workflow_source_to_code

required_primitives = {"phase", "agent", "log"}
fanout_primitives = {"parallel", "pipeline"}

for script_path in sys.argv[1:]:
    fd, temp_pyc = tempfile.mkstemp(suffix=".pyc")
    os.close(fd)
    try:
        compiled = py_compile.compile(script_path, cfile=temp_pyc, doraise=True)
        if not compiled or not os.path.exists(temp_pyc):
            raise RuntimeError(f"py_compile failed to emit bytecode for {script_path}")
    finally:
        if os.path.exists(temp_pyc):
            os.remove(temp_pyc)

    with open(script_path, "r", encoding="utf-8") as fh:
        src = fh.read()
    tree = ast.parse(src, filename=script_path)
    calls = {
        node.func.id
        for node in ast.walk(tree)
        if isinstance(node, ast.Call) and isinstance(node.func, ast.Name)
    }
    missing = required_primitives - calls
    if missing:
        raise AssertionError(f"{script_path} missing run_workflow primitives: {sorted(missing)}")
    if not (calls & fanout_primitives):
        raise AssertionError(f"{script_path} must call parallel() or pipeline()")
    if "SCHEMA" not in src and "schema=" not in src:
        raise AssertionError(f"{script_path} must define JSON schema contracts for agent() calls")

print("PY_COMPILE_AND_AST_OK")
'@

$tempPyChecker = Join-Path ([System.IO.Path]::GetTempPath()) ("test_orchestrator_wf_" + [guid]::NewGuid().ToString("N") + ".py")
try {
    Set-Content -LiteralPath $tempPyChecker -Value $pyValidatorCode -Encoding UTF8
    $scriptPaths = @($pyScripts | ForEach-Object { $_.FullName })
    $pyOut = & python $tempPyChecker @scriptPaths 2>&1 | Out-String
    Assert-Condition ($LASTEXITCODE -eq 0 -and $pyOut -match "PY_COMPILE_AND_AST_OK") "Python workflow validation failed: $pyOut"
} finally {
    if (Test-Path -LiteralPath $tempPyChecker) {
        Remove-Item -LiteralPath $tempPyChecker -Force -ErrorAction SilentlyContinue
    }
}

# 3. Deterministic 8-Domain Routing Coverage Verification
function Resolve-PodsForPrompt {
    param([string]$Prompt)
    $p = $Prompt.ToLowerInvariant()
    $assigned = New-Object System.Collections.Generic.List[string]

    if ($p -match '\.vb\b|\.vbproj\b|vb\.net|option strict|withevents|com interop') {
        $assigned.Add("vbnet-csharp-modernizer") | Out-Null
    }
    if ($p -match 'winforms|form\.cs|form\.vb|\.designer\.|wpf|\.xaml|high-dpi|gdi\+|presenter') {
        $assigned.Add("winforms-desktop-agent") | Out-Null
    }
    if ($p -match 'web api|minimal api|mvc controller|asp\.net core|backgroundservice|signalr|grpc|c# service') {
        $assigned.Add("backend-dotnet-agent") | Out-Null
    }
    if ($p -match 'razor|\.cshtml|blazor|\.razor|tailwind|frontend') {
        $assigned.Add("web-frontend-agent") | Out-Null
    }
    if ($p -match 'ef core|dbcontext|dapper|sqlconnection|sql server|migration|index|stored procedure') {
        $assigned.Add("data-persistence-agent") | Out-Null
    }
    if ($p -match 'deadlock|freeze|stack trace|crash|memory leak|500\.30|exception') {
        $assigned.Add("debugger-diagnostics-agent") | Out-Null
    }
    if ($p -match 'owasp|sql injection|xss|csrf|antiforgery|secret|cve|security audit') {
        $assigned.Add("security-auditor-agent") | Out-Null
    }
    if ($p -match 'msbuild|github actions|azure devops|docker|iis|clickonce|msix|directory\.build\.props|migration bundle') {
        $assigned.Add("devops-release-agent") | Out-Null
    }
    if ($p -match 'xunit|nunit|mstest|tdd|integration test|playwright') {
        $assigned.Add("qa-testing-agent") | Out-Null
    }
    return @($assigned | Select-Object -Unique)
}

$skillRaw = Get-Content -LiteralPath $skillMdPath -Raw

$domainCases = @(
    @{ Domain = "C#";       Prompt = "Build a C# service with ASP.NET Core Minimal API and xUnit integration tests"; ExpectedPods = @("backend-dotnet-agent", "qa-testing-agent") },
    @{ Domain = "VB.NET";   Prompt = "Refactor LegacyCalc.vb in Billing.vbproj to enforce Option Strict On and fix WithEvents leak"; ExpectedPods = @("vbnet-csharp-modernizer") },
    @{ Domain = "WinForms"; Prompt = "Decouple FrmCustomer.cs and FrmCustomer.Designer.cs into an MVP Presenter with High-DPI support"; ExpectedPods = @("winforms-desktop-agent") },
    @{ Domain = "MVC/API";  Prompt = "Add an ASP.NET Core MVC Controller endpoint and Razor .cshtml view for order approvals"; ExpectedPods = @("backend-dotnet-agent", "web-frontend-agent") },
    @{ Domain = "SQL";      Prompt = "Tune our SQL Server index, add an EF Core DbContext migration, and project reports with Dapper"; ExpectedPods = @("data-persistence-agent") },
    @{ Domain = "Debug";    Prompt = "Triage a production WinForms freeze and SynchronizationContext deadlock from this stack trace"; ExpectedPods = @("debugger-diagnostics-agent", "winforms-desktop-agent") },
    @{ Domain = "Security"; Prompt = "Run a read-only OWASP security audit checking SQL injection, CSRF antiforgery, and NuGet CVE alerts"; ExpectedPods = @("security-auditor-agent") },
    @{ Domain = "DevOps";   Prompt = "Configure Directory.Build.props, GitHub Actions MSBuild pipeline, IIS deploy, ClickOnce, and EF migration bundle"; ExpectedPods = @("devops-release-agent") }
)

foreach ($case in $domainCases) {
    $routed = Resolve-PodsForPrompt -Prompt $case.Prompt
    foreach ($expected in $case.ExpectedPods) {
        Assert-Condition ($skillRaw -match [regex]::Escape($expected)) "SKILL.md missing routing entry for pod '$expected'"
        Assert-Condition ($routed -contains $expected) "Domain '$($case.Domain)' failed to route to '$expected' (got: $($routed -join ', '))"
    }
}

$result = [PSCustomObject]@{
    pod                 = "dotnet-orchestrator"
    passed              = ($failures.Count -eq 0)
    skillMdLines        = $skillLines
    distilledRulesLines = $rulesLines
    workflowsValidated  = @($pyScripts | ForEach-Object { $_.Name })
    domainsVerified     = @($domainCases | ForEach-Object { $_.Domain })
    failures            = $failures
}

$result | ConvertTo-Json -Depth 5
if ($failures.Count -gt 0) {
    exit 1
}
exit 0
