using System.ComponentModel;
using System.Runtime.CompilerServices;
using DotNetCrew.Core;
using Microsoft.Extensions.AI;
using Xunit;

namespace DotNetCrew.Tests;

public sealed class DotNetCrewCoreTests
{
    private sealed class FakeChatClient : IChatClient
    {
        private readonly Queue<ChatResponse> _responses;

        public FakeChatClient(IEnumerable<ChatResponse> responses)
        {
            _responses = new Queue<ChatResponse>(responses);
        }

        public ChatClientMetadata Metadata => new("Fake", new Uri("http://localhost"), "fake-model");

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var next = _responses.Count > 0
                ? _responses.Dequeue()
                : new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));
            return Task.FromResult(next);
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var resp = await GetResponseAsync(messages, options, cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, resp.Text);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public void SkillContextLoader_LiteMode_StaysCompactAndLoadsPodRules()
    {
        var repoRoot = DeterministicToolRunner.LocateRepoRoot();
        var loader = new SkillContextLoader(repoRoot);

        var litePrompt = loader.BuildSystemPrompt(["winforms-desktop-agent"], liteMode: true);
        var fullPrompt = loader.BuildSystemPrompt(["winforms-desktop-agent"], liteMode: false);

        Assert.Contains("Core Constitution", litePrompt);
        Assert.Contains("winforms-desktop-agent (Lite)", litePrompt);
        Assert.True(litePrompt.Length < fullPrompt.Length, "Lite mode should inject strictly fewer tokens than Full mode.");
        Assert.True(SkillContextLoader.EstimateTokens(litePrompt) < 2500, "Lite mode system prompt should stay under 2,500 tokens.");
    }

    [Fact]
    public async Task BoundedAgentRunner_ExecutesToolCallAndReturnsFinalReply()
    {
        var called = false;
        [Description("Returns deterministic greeting")]
        string EchoTool(string name)
        {
            called = true;
            return $"Hello {name}";
        }

        var toolCallMsg = new ChatMessage(ChatRole.Assistant, [
            new FunctionCallContent("call_1", "echo_tool", new Dictionary<string, object?> { ["name"] = "DotNetCrew" })
        ]);
        var finalMsg = new ChatMessage(ChatRole.Assistant, "Tool confirmed: Hello DotNetCrew");

        using var fakeClient = new FakeChatClient([
            new ChatResponse(toolCallMsg),
            new ChatResponse(finalMsg)
        ]);

        var runner = new BoundedAgentRunner(
            fakeClient,
            new BotOptions { MaxToolIterations = 4 },
            [AIFunctionFactory.Create(EchoTool, "echo_tool")]);

        var result = await runner.RunTurnAsync("system", new List<ChatMessage>(), "Say hi");

        Assert.True(called);
        Assert.False(result.HitIterationCap);
        Assert.Equal(1, result.ToolCallsExecuted);
        Assert.Contains("Hello DotNetCrew", result.Reply);
    }

    [Fact]
    public async Task BoundedAgentRunner_EnforcesMaxToolIterationsCap()
    {
        [Description("Dummy tool")]
        string LoopTool() => "still working";

        var infiniteCalls = Enumerable.Range(0, 10).Select(i =>
            new ChatResponse(new ChatMessage(ChatRole.Assistant, [
                new FunctionCallContent($"c_{i}", "loop_tool", new Dictionary<string, object?>())
            ])));

        using var fakeClient = new FakeChatClient(infiniteCalls);
        var runner = new BoundedAgentRunner(
            fakeClient,
            new BotOptions { MaxToolIterations = 3 },
            [AIFunctionFactory.Create(LoopTool, "loop_tool")]);

        var result = await runner.RunTurnAsync("system", new List<ChatMessage>(), "Trigger loop");

        Assert.True(result.HitIterationCap);
        Assert.Equal(3, result.ToolCallsExecuted);
        Assert.Contains("MaxToolIterations", result.Reply);
    }

    [Fact]
    public async Task DeterministicToolRunner_RouteAndDryRunSmoke_WorkZeroTokens()
    {
        var repoRoot = DeterministicToolRunner.LocateRepoRoot();
        var runner = new DeterministicToolRunner(repoRoot);

        var route = await runner.RouteAsync("Generate a PowerPoint diagram of our WinForms app");
        Assert.Equal(0, route.ExitCode);
        Assert.Contains("docs-architecture-presenter", route.StdOut);
        Assert.Contains("winforms-desktop-agent", route.StdOut);

        var smoke = await runner.SmokeTestAsync("https://api.example.com", dryRun: true);
        Assert.Equal(0, smoke.ExitCode);
        Assert.Contains("\"verdict\":  \"PASS\"", smoke.StdOut);
    }
}
