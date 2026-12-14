using System.Text;

namespace DotNetCrew.Core;

/// <summary>
/// Builds minimal-token system prompts by loading AGENTS.md + only the matched pods'
/// compact distilled-rules.md (LiteMode) or full SKILL.md (FullMode).
/// </summary>
public sealed class SkillContextLoader
{
    private readonly string _repoRoot;

    public SkillContextLoader(string repoRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        _repoRoot = Path.GetFullPath(repoRoot);
    }

    public string BuildSystemPrompt(IEnumerable<string> podNames, bool liteMode = true, int maxChars = 16000)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are DotNetCrew, a disciplined C# and VB.NET engineering assistant.");
        sb.AppendLine("Prefer deterministic tool outputs over guessing. Keep answers concise, accurate, and actionable.");
        sb.AppendLine();

        var agentsPath = Path.Combine(_repoRoot, "AGENTS.md");
        if (File.Exists(agentsPath))
        {
            sb.AppendLine("## Core Constitution (AGENTS.md)");
            sb.AppendLine(File.ReadAllText(agentsPath).Trim());
            sb.AppendLine();
        }

        var skillsRoot = Path.Combine(_repoRoot, ".skills");
        foreach (var rawPod in podNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var pod = rawPod.Trim();
            if (string.IsNullOrEmpty(pod) || pod.Contains("..") || pod.Contains('/') || pod.Contains('\\'))
            {
                continue;
            }

            var podDir = Path.Combine(skillsRoot, pod);
            if (!Directory.Exists(podDir))
            {
                continue;
            }

            var targetFile = liteMode
                ? Path.Combine(podDir, "memory", "distilled-rules.md")
                : Path.Combine(podDir, "SKILL.md");

            if (!File.Exists(targetFile))
            {
                targetFile = Path.Combine(podDir, "SKILL.md");
            }

            if (File.Exists(targetFile))
            {
                var content = File.ReadAllText(targetFile).Trim();
                if (sb.Length + content.Length + 64 > maxChars)
                {
                    var remaining = Math.Max(0, maxChars - sb.Length - 64);
                    if (remaining > 200)
                    {
                        sb.AppendLine($"## Pod Rules: {pod} (truncated to fit token budget)");
                        sb.AppendLine(content[..remaining]);
                    }
                    break;
                }

                sb.AppendLine($"## Pod Rules: {pod} ({(liteMode ? "Lite" : "Full")})");
                sb.AppendLine(content);
                sb.AppendLine();
            }
        }

        return sb.ToString().Trim();
    }

    public static int EstimateTokens(string text) =>
        string.IsNullOrEmpty(text) ? 0 : (int)Math.Ceiling(text.Length / 4.0);
}
