namespace DotNetCrew.Core;

/// <summary>
/// Configuration options for the independent DotNetCrew Bot and Core runtime.
/// Defaults to local offline Ollama ($0 cloud token cost).
/// </summary>
public sealed class BotOptions
{
    /// <summary>OpenAI-compatible base URL (Ollama default: http://localhost:11434/v1, LM Studio: http://localhost:1234/v1).</summary>
    public string Endpoint { get; init; } =
        Environment.GetEnvironmentVariable("DOTNETCREW_ENDPOINT") ?? "http://localhost:11434/v1";

    /// <summary>Model name (e.g., qwen2.5-coder:7b, qwen2.5-coder:3b, or any cloud OpenAI-compatible model).</summary>
    public string Model { get; init; } =
        Environment.GetEnvironmentVariable("DOTNETCREW_MODEL") ?? "qwen2.5-coder:7b";

    /// <summary>Optional API key read from environment (empty for local offline Ollama / LM Studio).</summary>
    public string? ApiKey { get; init; } =
        Environment.GetEnvironmentVariable("DOTNETCREW_API_KEY");

    /// <summary>Hard upper bound on consecutive tool-calling iterations to prevent runaway loops.</summary>
    public int MaxToolIterations { get; init; } = 6;

    /// <summary>HTTP &amp; tool execution timeout in seconds.</summary>
    public int TimeoutSeconds { get; init; } = 120;

    /// <summary>When true, injects only AGENTS.md + matched pod distilled-rules.md (~1.4k tokens) instead of full SKILL.md files.</summary>
    public bool LiteMode { get; init; } = true;
}
