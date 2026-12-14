using DotNetCrew.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(args);

// CRITICAL stdio MCP discipline: stdout is reserved exclusively for JSON-RPC frames!
// Route ALL logs to stderr so nothing ever corrupts the MCP transport stream.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

var repoRoot = DeterministicToolRunner.LocateRepoRoot();
builder.Services.AddSingleton(new DeterministicToolRunner(repoRoot));

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
