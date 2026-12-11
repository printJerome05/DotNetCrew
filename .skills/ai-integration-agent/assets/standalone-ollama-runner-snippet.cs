// Starter outline: Standalone .NET 9 Local AI Runner using Microsoft.Extensions.AI + Ollama
// Loads any .skills/<pod>/SKILL.md + memory/distilled-rules.md as system context with bounded timeout.
// Verify exact package versions via Microsoft Learn MCP before adding NuGet PackageReferences.
using Microsoft.Extensions.AI;

public sealed class SkillRunner(IChatClient chatClient)
{
    public async Task<string> RunWithSkillAsync(string skillFolder, string userPrompt, CancellationToken ct)
    {
        var skillMd = await File.ReadAllTextAsync(Path.Combine(skillFolder, "SKILL.md"), ct);
        var rulesPath = Path.Combine(skillFolder, "memory", "distilled-rules.md");
        var rulesMd = File.Exists(rulesPath) ? await File.ReadAllTextAsync(rulesPath, ct) : string.Empty;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(90));

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, $"{skillMd}\n\n{rulesMd}"),
            new(ChatRole.User, userPrompt)
        };

        var response = await chatClient.GetResponseAsync(messages, cancellationToken: timeoutCts.Token);
        return response.Text ?? string.Empty;
    }
}
