using System.ComponentModel;
using DotNetCrew.Core;
using ModelContextProtocol.Server;

namespace DotNetCrew.Mcp;

/// <summary>
/// Exposes DotNetCrew's zero-token deterministic tools over local stdio MCP so cloud or local
/// AI IDEs receive compact JSON reports instead of burning tens of thousands of tokens reading files.
/// </summary>
[McpServerToolType]
public sealed class DotNetCrewMcpTools
{
    private readonly DeterministicToolRunner _runner;

    public DotNetCrewMcpTools(DeterministicToolRunner runner)
    {
        _runner = runner;
    }

    [McpServerTool(Name = "dotnetcrew_route"), Description("Deterministically routes a C#/VB.NET prompt to the matching DotNetCrew specialist pods (0 LLM tokens).")]
    public async Task<string> RouteAsync(
        [Description("User task or question to route")] string prompt,
        CancellationToken ct = default)
    {
        var res = await _runner.RouteAsync(prompt, ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut;
    }

    [McpServerTool(Name = "dotnetcrew_inspect"), Description("Extracts a deterministic .NET system-map.json (projects, TFMs, API routes, WinForms/WPF/Blazor views, DbContexts, entities, config key names) with 0 LLM tokens.")]
    public async Task<string> InspectAsync(
        [Description("Target .NET solution or project directory path")] string path,
        CancellationToken ct = default)
    {
        var res = await _runner.InspectAsync(path, ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut;
    }

    [McpServerTool(Name = "dotnetcrew_audit"), Description("Runs all 12 deterministic DotNetCrew static scanners (Security, WinForms Designer, VB.NET Strict, Data/SQLi, Backend, Razor/Blazor, WCAG Design, Reporting, Perf, AI Safety, Release, Deployment) and returns a compact report (0 LLM tokens).")]
    public async Task<string> AuditAsync(
        [Description("Target .NET solution or project directory path")] string path,
        [Description("Output format: Json or Markdown")] string format = "Json",
        CancellationToken ct = default)
    {
        var cleanFmt = format.Equals("Markdown", StringComparison.OrdinalIgnoreCase) ? "Markdown" : "Json";
        var res = await _runner.AuditAsync(path, cleanFmt, ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut;
    }

    [McpServerTool(Name = "dotnetcrew_generate_docs"), Description("Generates Mermaid diagrams, editable Draw.io XML, native PowerPoint (.pptx), and interactive HTML slides from a .NET solution (0 LLM tokens).")]
    public async Task<string> GenerateDocsAsync(
        [Description("Target .NET solution or project directory path")] string path,
        [Description("Output directory for generated architecture artifacts")] string? outDir = null,
        [Description("Presentation deck title")] string? title = null,
        CancellationToken ct = default)
    {
        var res = await _runner.GenerateDocsAsync(path, outDir, title, ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut;
    }

    [McpServerTool(Name = "dotnetcrew_smoke_test"), Description("Runs DotNetCrew post-deploy liveness/readiness/TLS/security-header smoke test (supports dryRun=true for offline validation).")]
    public async Task<string> SmokeTestAsync(
        [Description("Target HTTPS/HTTP base URL (e.g., https://api.example.com)")] string baseUrl,
        [Description("Optional Windows Service name to verify Running")] string? serviceName = null,
        [Description("When true, returns planned checks without making network calls")] bool dryRun = false,
        CancellationToken ct = default)
    {
        var res = await _runner.SmokeTestAsync(baseUrl, serviceName, dryRun, ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut;
    }
}
