using System.ComponentModel;
using Microsoft.Extensions.AI;

namespace DotNetCrew.Core;

public sealed record AgentRunResult(
    string Reply,
    int ToolCallsExecuted,
    bool HitIterationCap,
    int EstimatedSystemPromptTokens,
    long? ReportedInputTokens,
    long? ReportedOutputTokens);

/// <summary>
/// Bounded multi-turn agent loop over any Microsoft.Extensions.AI IChatClient.
/// Enforces a hard MaxToolIterations cap and registers read-only deterministic DotNetCrew tools.
/// </summary>
public sealed class BoundedAgentRunner
{
    private readonly IChatClient _chatClient;
    private readonly BotOptions _options;
    private readonly IReadOnlyList<AIFunction> _tools;

    public BoundedAgentRunner(IChatClient chatClient, BotOptions options, IReadOnlyList<AIFunction>? tools = null)
    {
        _chatClient = chatClient ?? throw new ArgumentNullException(nameof(chatClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _tools = tools ?? Array.Empty<AIFunction>();
    }

    public static IReadOnlyList<AIFunction> CreateReadOnlyTools(DeterministicToolRunner runner, string workspaceRoot)
    {
        var resolvedWorkspace = Path.GetFullPath(workspaceRoot);

        [Description("Run DotNetCrew's zero-token 12-scanner static audit on a target .NET directory and return compact JSON findings.")]
        async Task<string> RunAudit([Description("Relative or absolute path inside the workspace")] string? path = null, CancellationToken ct = default)
        {
            var target = ResolveSafePath(resolvedWorkspace, path);
            var res = await runner.AuditAsync(target, "Json", ct).ConfigureAwait(false);
            return Truncate(string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut, 6000);
        }

        [Description("Extract a deterministic .NET system map JSON (projects, TFMs, API routes, WinForms/WPF/Blazor views, DbContexts, entities).")]
        async Task<string> ExtractSystemMap([Description("Relative or absolute path inside the workspace")] string? path = null, CancellationToken ct = default)
        {
            var target = ResolveSafePath(resolvedWorkspace, path);
            var res = await runner.InspectAsync(target, ct).ConfigureAwait(false);
            return Truncate(string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr : res.StdOut, 6000);
        }

        [Description("Read a bounded slice of lines from a text/code file inside the workspace (max 150 lines per call).")]
        string ReadCodeSlice(
            [Description("Relative or absolute path to file inside workspace")] string filePath,
            [Description("1-based starting line number")] int startLine = 1,
            [Description("Number of lines to read (1..150)")] int lineCount = 80)
        {
            var full = ResolveSafePath(resolvedWorkspace, filePath);
            if (!File.Exists(full)) return $"File not found: {filePath}";
            var start = Math.Max(1, startLine);
            var count = Math.Clamp(lineCount, 1, 150);
            var lines = File.ReadLines(full).Skip(start - 1).Take(count)
                .Select((line, idx) => $"{start + idx}: {line}");
            return Truncate(string.Join(Environment.NewLine, lines), 6000);
        }

        return
        [
            AIFunctionFactory.Create(RunAudit, "dotnetcrew_audit"),
            AIFunctionFactory.Create(ExtractSystemMap, "dotnetcrew_inspect"),
            AIFunctionFactory.Create(ReadCodeSlice, "dotnetcrew_read_file_slice")
        ];
    }

    public async Task<AgentRunResult> RunTurnAsync(
        string systemPrompt,
        IList<ChatMessage> conversation,
        string userPrompt,
        CancellationToken ct = default)
    {
        if (conversation.Count == 0 || conversation[0].Role != ChatRole.System)
        {
            conversation.Insert(0, new ChatMessage(ChatRole.System, systemPrompt));
        }

        conversation.Add(new ChatMessage(ChatRole.User, userPrompt));

        var chatOptions = new ChatOptions
        {
            ModelId = _options.Model,
            Tools = _tools.Cast<AITool>().ToList()
        };

        var toolMap = _tools.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var toolCallsExecuted = 0;
        long totalIn = 0;
        long totalOut = 0;
        var hasUsage = false;
        var maxIter = Math.Max(1, _options.MaxToolIterations);

        for (var iteration = 0; iteration < maxIter; iteration++)
        {
            var response = await _chatClient.GetResponseAsync(conversation, chatOptions, ct).ConfigureAwait(false);
            if (response.Usage is not null)
            {
                hasUsage = true;
                totalIn += response.Usage.InputTokenCount ?? 0;
                totalOut += response.Usage.OutputTokenCount ?? 0;
            }

            var assistantMsg = response.Messages.FirstOrDefault() ?? new ChatMessage(ChatRole.Assistant, string.Empty);
            conversation.Add(assistantMsg);

            var calls = assistantMsg.Contents.OfType<FunctionCallContent>().ToList();
            if (calls.Count == 0)
            {
                return new AgentRunResult(
                    assistantMsg.Text ?? string.Empty,
                    toolCallsExecuted,
                    HitIterationCap: false,
                    SkillContextLoader.EstimateTokens(systemPrompt),
                    hasUsage ? totalIn : null,
                    hasUsage ? totalOut : null);
            }

            foreach (var call in calls)
            {
                toolCallsExecuted++;
                object? toolOutput;
                if (toolMap.TryGetValue(call.Name, out var fn))
                {
                    try
                    {
                        var args = call.Arguments is not null
                            ? new AIFunctionArguments(call.Arguments)
                            : new AIFunctionArguments();
                        toolOutput = await fn.InvokeAsync(args, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        Console.Error.WriteLine($"[WARN] Tool '{call.Name}' threw {ex.GetType().Name}: {ex.Message}");
                        toolOutput = $"Tool '{call.Name}' failed: {ex.Message}";
                    }
                }
                else
                {
                    toolOutput = $"Unknown tool: {call.Name}";
                }

                conversation.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(call.CallId, toolOutput?.ToString() ?? string.Empty)]));
            }
        }

        return new AgentRunResult(
            $"[Stopped: reached MaxToolIterations ({maxIter}) cap. Review tool output above or narrow the request.]",
            toolCallsExecuted,
            HitIterationCap: true,
            SkillContextLoader.EstimateTokens(systemPrompt),
            hasUsage ? totalIn : null,
            hasUsage ? totalOut : null);
    }

    private static string ResolveSafePath(string workspaceRoot, string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested)) return workspaceRoot;
        var candidate = Path.IsPathRooted(requested)
            ? Path.GetFullPath(requested)
            : Path.GetFullPath(Path.Combine(workspaceRoot, requested));
        if (!candidate.StartsWith(workspaceRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException($"Path escapes workspace boundary: {requested}");
        }
        return candidate;
    }

    private static string Truncate(string value, int maxChars) =>
        value.Length <= maxChars ? value : value[..maxChars] + "\n... (truncated for token efficiency)";
}
