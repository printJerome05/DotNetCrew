using System.Diagnostics;
using System.Text;

namespace DotNetCrew.Core;

public sealed record CommandOutput(int ExitCode, string StdOut, string StdErr);

/// <summary>
/// Invokes DotNetCrew's zero-token PowerShell CLI (Invoke-DotNetCrew.ps1) safely using ArgumentList
/// (never shell string concatenation) with CancellationToken timeouts.
/// </summary>
public sealed class DeterministicToolRunner
{
    private readonly string _repoRoot;
    private readonly string _cliScriptPath;

    public DeterministicToolRunner(string repoRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        _repoRoot = Path.GetFullPath(repoRoot);
        _cliScriptPath = Path.Combine(_repoRoot, "Invoke-DotNetCrew.ps1");
        if (!File.Exists(_cliScriptPath))
        {
            throw new FileNotFoundException($"Invoke-DotNetCrew.ps1 not found under repo root: {_repoRoot}", _cliScriptPath);
        }
    }

    public string RepoRoot => _repoRoot;

    public static string LocateRepoRoot(string? startDirectory = null)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(startDirectory ?? Environment.CurrentDirectory));
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Invoke-DotNetCrew.ps1")) &&
                Directory.Exists(Path.Combine(dir.FullName, ".skills")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        // Also check relative to AppContext.BaseDirectory (e.g. bin/Debug/net9.0)
        dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Invoke-DotNetCrew.ps1")) &&
                Directory.Exists(Path.Combine(dir.FullName, ".skills")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate DotNetCrew root containing Invoke-DotNetCrew.ps1 and .skills/.");
    }

    public Task<CommandOutput> RouteAsync(string prompt, CancellationToken ct = default) =>
        RunCliAsync(["route", "-Prompt", prompt], ct);

    public Task<CommandOutput> InspectAsync(string targetPath, CancellationToken ct = default) =>
        RunCliAsync(["inspect", "-Path", targetPath], ct);

    public Task<CommandOutput> AuditAsync(string targetPath, string format = "Json", CancellationToken ct = default) =>
        RunCliAsync(["audit", "-Path", targetPath, "-Format", format], ct);

    public Task<CommandOutput> GenerateDocsAsync(string targetPath, string? outDir = null, string? title = null, CancellationToken ct = default)
    {
        var args = new List<string> { "docs", "-Path", targetPath };
        if (!string.IsNullOrWhiteSpace(outDir)) { args.Add("-OutDir"); args.Add(outDir); }
        if (!string.IsNullOrWhiteSpace(title)) { args.Add("-Title"); args.Add(title); }
        return RunCliAsync(args, ct);
    }

    public Task<CommandOutput> SmokeTestAsync(string baseUrl, string? serviceName = null, bool dryRun = false, CancellationToken ct = default)
    {
        var args = new List<string> { "smoke", "-BaseUrl", baseUrl };
        if (!string.IsNullOrWhiteSpace(serviceName)) { args.Add("-ServiceName"); args.Add(serviceName); }
        if (dryRun) { args.Add("-DryRun"); }
        return RunCliAsync(args, ct);
    }

    public async Task<CommandOutput> RunCliAsync(IReadOnlyList<string> cliArgs, CancellationToken ct = default)
    {
        var shell = OperatingSystem.IsWindows() ? "powershell" : "pwsh";
        var psi = new ProcessStartInfo
        {
            FileName = shell,
            WorkingDirectory = _repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        psi.ArgumentList.Add("-NoProfile");
        if (OperatingSystem.IsWindows())
        {
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
        }
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(_cliScriptPath);
        foreach (var arg in cliArgs)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start {shell} for Invoke-DotNetCrew.ps1.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        return new CommandOutput(process.ExitCode, stdout.ToString().Trim(), stderr.ToString().Trim());
    }
}
