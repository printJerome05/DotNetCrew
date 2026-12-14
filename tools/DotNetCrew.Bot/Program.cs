using System.Text.Json;
using DotNetCrew.Core;
using Microsoft.Extensions.AI;

namespace DotNetCrew.Bot;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            PrintHelp();
            return 0;
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        try
        {
            var repoRoot = DeterministicToolRunner.LocateRepoRoot();
            var runner = new DeterministicToolRunner(repoRoot);
            var cmd = args[0].ToLowerInvariant();

            switch (cmd)
            {
                // --- TIER 1: ZERO-TOKEN DETERMINISTIC COMMANDS (0 LLM TOKENS) ---
                case "route":
                {
                    var prompt = GetOption(args, "--prompt") ?? (args.Length > 1 ? args[1] : "");
                    if (string.IsNullOrWhiteSpace(prompt))
                    {
                        Console.Error.WriteLine("Usage: dotnetcrew-bot route \"<prompt>\"");
                        return 2;
                    }
                    return Emit(await runner.RouteAsync(prompt, cts.Token));
                }
                case "inspect":
                {
                    var path = GetOption(args, "--path") ?? (args.Length > 1 && !args[1].StartsWith('-') ? args[1] : ".");
                    return Emit(await runner.InspectAsync(path, cts.Token));
                }
                case "audit":
                {
                    var path = GetOption(args, "--path") ?? (args.Length > 1 && !args[1].StartsWith('-') ? args[1] : ".");
                    var format = GetOption(args, "--format") ?? "Json";
                    return Emit(await runner.AuditAsync(path, format, cts.Token));
                }
                case "docs":
                {
                    var path = GetOption(args, "--path") ?? (args.Length > 1 && !args[1].StartsWith('-') ? args[1] : ".");
                    var outDir = GetOption(args, "--out");
                    var title = GetOption(args, "--title");
                    return Emit(await runner.GenerateDocsAsync(path, outDir, title, cts.Token));
                }
                case "smoke":
                {
                    var url = GetOption(args, "--url") ?? (args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "");
                    if (string.IsNullOrWhiteSpace(url))
                    {
                        Console.Error.WriteLine("Usage: dotnetcrew-bot smoke https://api.example.com [--dry-run]");
                        return 2;
                    }
                    var svc = GetOption(args, "--service");
                    var dryRun = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);
                    return Emit(await runner.SmokeTestAsync(url, svc, dryRun, cts.Token));
                }

                // --- TIER 2: INDEPENDENT LOCAL / PROVIDER-AGNOSTIC AI BOT ($0 CLOUD COST VIA OLLAMA) ---
                case "ask":
                {
                    var prompt = GetOption(args, "--prompt") ?? (args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "");
                    if (string.IsNullOrWhiteSpace(prompt))
                    {
                        Console.Error.WriteLine("Usage: dotnetcrew-bot ask \"<question>\" [--path <dir>] [--model qwen2.5-coder:7b]");
                        return 2;
                    }
                    var workspace = GetOption(args, "--path") ?? Environment.CurrentDirectory;
                    var options = BuildOptions(args);
                    return await RunSinglePromptAsync(runner, repoRoot, workspace, prompt, options, cts.Token);
                }
                case "fix":
                {
                    var workspace = GetOption(args, "--path") ?? Environment.CurrentDirectory;
                    Console.Error.WriteLine($"[DotNetCrew] Step 1/2: Running 0-token static audit on {workspace} ...");
                    var auditOut = await runner.AuditAsync(workspace, "Json", cts.Token);
                    var options = BuildOptions(args);
                    var fixPrompt = $"Review these deterministic DotNetCrew audit findings and provide exact minimal code fixes (file:line + corrected snippet):\n\n{auditOut.StdOut}";
                    Console.Error.WriteLine($"[DotNetCrew] Step 2/2: Sending compact findings to {options.Model} at {options.Endpoint} ...");
                    return await RunSinglePromptAsync(runner, repoRoot, workspace, fixPrompt, options, cts.Token);
                }
                case "chat":
                {
                    var workspace = GetOption(args, "--path") ?? Environment.CurrentDirectory;
                    var options = BuildOptions(args);
                    return await RunReplAsync(runner, repoRoot, workspace, options, cts.Token);
                }
                default:
                    Console.Error.WriteLine($"Unknown command: {cmd}");
                    PrintHelp();
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ERROR] {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> RunSinglePromptAsync(
        DeterministicToolRunner runner,
        string repoRoot,
        string workspace,
        string prompt,
        BotOptions options,
        CancellationToken ct)
    {
        var pods = await ResolvePodsAsync(runner, prompt, ct);
        var loader = new SkillContextLoader(repoRoot);
        var systemPrompt = loader.BuildSystemPrompt(pods, options.LiteMode);

        using var client = new OpenAiCompatibleChatClient(options);
        var tools = BoundedAgentRunner.CreateReadOnlyTools(runner, workspace);
        var agent = new BoundedAgentRunner(client, options, tools);
        var conversation = new List<ChatMessage>();

        var result = await agent.RunTurnAsync(systemPrompt, conversation, prompt, ct);
        Console.WriteLine(result.Reply);
        Console.Error.WriteLine(
            $"\n[DotNetCrew] Pods=[{string.Join(", ", pods)}] | Mode={(options.LiteMode ? "Lite" : "Full")} | SysPrompt~{result.EstimatedSystemPromptTokens} tok | Tools={result.ToolCallsExecuted} | Model={options.Model}");
        return 0;
    }

    private static async Task<int> RunReplAsync(
        DeterministicToolRunner runner,
        string repoRoot,
        string workspace,
        BotOptions options,
        CancellationToken ct)
    {
        Console.WriteLine($"DotNetCrew Independent Bot | Model: {options.Model} | Endpoint: {options.Endpoint} | Mode: {(options.LiteMode ? "Lite (Low-Token)" : "Full")}");
        Console.WriteLine("Type a C#/VB.NET question, '/audit' (0 tokens), '/inspect' (0 tokens), or '/exit'.");

        var loader = new SkillContextLoader(repoRoot);
        using var client = new OpenAiCompatibleChatClient(options);
        var tools = BoundedAgentRunner.CreateReadOnlyTools(runner, workspace);
        var agent = new BoundedAgentRunner(client, options, tools);
        var conversation = new List<ChatMessage>();

        while (!ct.IsCancellationRequested)
        {
            Console.Write("\ndotnetcrew> ");
            var line = Console.ReadLine();
            if (line is null || line.Trim().Equals("/exit", StringComparison.OrdinalIgnoreCase)) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.Trim().Equals("/audit", StringComparison.OrdinalIgnoreCase))
            {
                Emit(await runner.AuditAsync(workspace, "Markdown", ct));
                continue;
            }
            if (line.Trim().Equals("/inspect", StringComparison.OrdinalIgnoreCase))
            {
                Emit(await runner.InspectAsync(workspace, ct));
                continue;
            }

            var pods = await ResolvePodsAsync(runner, line, ct);
            var systemPrompt = loader.BuildSystemPrompt(pods, options.LiteMode);
            var result = await agent.RunTurnAsync(systemPrompt, conversation, line, ct);
            Console.WriteLine();
            Console.WriteLine(result.Reply);
            Console.Error.WriteLine($"[Pods={string.Join(",", pods)} | Sys~{result.EstimatedSystemPromptTokens} tok | Tools={result.ToolCallsExecuted}]");
        }
        return 0;
    }

    private static async Task<string[]> ResolvePodsAsync(DeterministicToolRunner runner, string prompt, CancellationToken ct)
    {
        var routeOut = await runner.RouteAsync(prompt, ct);
        if (routeOut.ExitCode == 0 && !string.IsNullOrWhiteSpace(routeOut.StdOut))
        {
            try
            {
                using var doc = JsonDocument.Parse(routeOut.StdOut);
                if (doc.RootElement.TryGetProperty("assignedPods", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    var list = arr.EnumerateArray()
                        .Select(e => e.GetString())
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Cast<string>()
                        .Take(3)
                        .ToArray();
                    if (list.Length > 0) return list;
                }
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"[WARN] Could not parse Resolve-Pods JSON: {ex.Message}");
            }
        }
        return ["dotnet-orchestrator"];
    }

    private static BotOptions BuildOptions(string[] args) => new()
    {
        Endpoint = GetOption(args, "--endpoint") ?? new BotOptions().Endpoint,
        Model = GetOption(args, "--model") ?? new BotOptions().Model,
        ApiKey = GetOption(args, "--api-key") ?? new BotOptions().ApiKey,
        LiteMode = !args.Contains("--full", StringComparer.OrdinalIgnoreCase)
    };

    private static string? GetOption(string[] args, string flag)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(flag, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private static int Emit(CommandOutput output)
    {
        if (!string.IsNullOrWhiteSpace(output.StdOut)) Console.WriteLine(output.StdOut);
        if (!string.IsNullOrWhiteSpace(output.StdErr)) Console.Error.WriteLine(output.StdErr);
        return output.ExitCode;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            DotNetCrew Standalone Bot & Zero-Token CLI

            ZERO-TOKEN DETERMINISTIC COMMANDS (0 LLM Tokens, $0 Cost):
              dotnetcrew-bot route "<prompt>"                         Assign specialist pods deterministically
              dotnetcrew-bot inspect <path>                           Extract .NET system-map.json
              dotnetcrew-bot docs <path> [--out <dir>] [--title "..."] Generate Mermaid, Draw.io, PPTX & HTML deck
              dotnetcrew-bot audit <path> [--format Json|Markdown]    Run all 12 static .NET domain scanners
              dotnetcrew-bot smoke <url> [--service <name>] [--dry-run] Run post-deploy health/TLS smoke test

            INDEPENDENT AI BOT COMMANDS ($0 Cloud Cost via Local Ollama / LM Studio):
              dotnetcrew-bot ask "<question>" [--path <dir>] [--model qwen2.5-coder:7b] [--endpoint http://localhost:11434/v1] [--full]
              dotnetcrew-bot fix --path <dir> [--model qwen2.5-coder:7b]  (0-token audit first -> targeted AI fixes)
              dotnetcrew-bot chat [--path <dir>] [--model qwen2.5-coder:7b]

            Environment Variables:
              DOTNETCREW_ENDPOINT  (default: http://localhost:11434/v1)
              DOTNETCREW_MODEL     (default: qwen2.5-coder:7b)
              DOTNETCREW_API_KEY   (optional; blank for local Ollama / LM Studio)
            """);
    }
}
