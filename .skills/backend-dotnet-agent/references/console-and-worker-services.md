# Console CLIs, BackgroundService Workers & Windows Services

## Table of Contents
1. [Modern Console CLIs (`System.CommandLine` & `Spectre.Console`)](#1-modern-console-clis-systemcommandline--spectreconsole)
2. [Generic Host & `BackgroundService` Lifecycle](#2-generic-host--backgroundservice-lifecycle)
3. [Scoped DI Inside Singleton Workers (`IServiceScopeFactory`)](#3-scoped-di-inside-singleton-workers-iservicescopefactory)
4. [Tick Loops with `PeriodicTimer` vs `Task.Delay`](#4-tick-loops-with-periodictimer-vs-taskdelay)
5. [Producer-Consumer Backpressure with `System.Threading.Channels`](#5-producer-consumer-backpressure-with-systemthreadingchannels)
6. [Windows Services: Modern `UseWindowsService()` & Legacy `ServiceBase` (C# & VB.NET)](#6-windows-services-modern-usewindowsservice--legacy-servicebase-c--vbnet)
7. [Scheduled Jobs: Quartz.NET, Hangfire & Idempotency](#7-scheduled-jobs-quartznet-hangfire--idempotency)

---

## 1. Modern Console CLIs (`System.CommandLine` & `Spectre.Console`)

Console tools run both interactively on developer workstations and unattended inside Task Scheduler / CI / cron pipelines:

- **Exit Codes & Streams:** Return `0` on success and distinct non-zero exit codes (`1` execution failure, `2` invalid CLI arguments, `130` Ctrl+C cancellation). Write machine-parsable output (JSON/CSV) to `stdout` and diagnostic progress/errors to `stderr` when `--json` or non-interactive redirection (`Console.IsOutputRedirected`) is detected.
- **Cooperative Ctrl+C / SIGTERM:** Wire `PosixSignalRegistration` / `Console.CancelKeyPress` (handled automatically when using `Host.CreateApplicationBuilder(args)` or `System.CommandLine`'s `InvocationContext.GetCancellationToken()`) so in-flight DB transactions or file writes flush cleanly instead of corrupting half-written files.
- **`Spectre.Console` Guardrail:** Disable interactive spinners/prompts (`AnsiConsole.Profile.Capabilities.Interactive`) when `--non-interactive` or CI environment variables are set—otherwise unattended scheduled jobs hang forever waiting for keystrokes!

---

## 2. Generic Host & `BackgroundService` Lifecycle

When hosting workers inside `Microsoft.Extensions.Hosting`:

1. **Never block `ExecuteAsync` synchronously before the first `await`:** Until `ExecuteAsync` yields, `IHost.StartAsync` may block subsequent `IHostedService` registrations from starting. Either use `await Task.Yield()` if doing synchronous warm-up or keep everything truly async.
2. **Enable Fatal Exception Visibility (.NET 6+):** By default in .NET 6+, an unhandled exception thrown out of `BackgroundService.ExecuteAsync` stops the host (`BackgroundServiceExceptionBehavior.StopHost`). Still wrap the inner per-iteration unit of work in a `try/catch` that logs structured context and applies backoff, while **always rethrowing or exiting cleanly when `OperationCanceledException` occurs and `stoppingToken.IsCancellationRequested` is true**:

```csharp
catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
{
    logger.LogInformation("Worker graceful shutdown requested.");
    break;
}
catch (Exception ex)
{
    logger.LogError(ex, "Worker iteration failed; backing off before retry.");
    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
}
```

3. **Configure `ShutdownTimeout`:** Default host shutdown grace period is 30 seconds (`HostOptions.ShutdownTimeout = TimeSpan.FromSeconds(45)`). Ensure long batch processors checkpoint progress frequently and honor `stoppingToken` well inside that window.

---

## 3. Scoped DI Inside Singleton Workers (`IServiceScopeFactory`)

`BackgroundService` and `IHostedService` instances are **Singletons**. Injecting `AppDbContext` or a `Scoped` service directly into their constructor is a severe anti-pattern (either crashing on startup when `ValidateScopes` is enabled or keeping a single non-thread-safe `DbContext` alive forever).

### Correct Pattern (C# & VB.NET)

**C# (`CreateAsyncScope`):**
```csharp
public sealed class OutboxRelayWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxRelayWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IOutboxBatchProcessor>();
            await processor.ProcessNextBatchAsync(stoppingToken);
        }
    }
}
```

**VB.NET (`CreateScope`):**
```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports Microsoft.Extensions.DependencyInjection
Imports Microsoft.Extensions.Hosting
Imports Microsoft.Extensions.Logging
Imports System.Threading
Imports System.Threading.Tasks

Public NotInheritable Class OutboxRelayWorker
    Inherits BackgroundService

    Private ReadOnly _scopeFactory As IServiceScopeFactory
    Private ReadOnly _logger As ILogger(Of OutboxRelayWorker)

    Public Sub New(scopeFactory As IServiceScopeFactory, logger As ILogger(Of OutboxRelayWorker))
        _scopeFactory = scopeFactory
        _logger = logger
    End Sub

    Protected Overrides Async Function ExecuteAsync(stoppingToken As CancellationToken) As Task
        Using timer As New PeriodicTimer(TimeSpan.FromSeconds(5))
            While Await timer.WaitForNextTickAsync(stoppingToken)
                Try
                    Using scope As IServiceScope = _scopeFactory.CreateScope()
                        Dim processor = scope.ServiceProvider.GetRequiredService(Of IOutboxBatchProcessor)()
                        Await processor.ProcessNextBatchAsync(stoppingToken)
                    End Using
                Catch ex As OperationCanceledException When stoppingToken.IsCancellationRequested
                    Exit While
                Catch ex As Exception
                    _logger.LogError(ex, "Outbox relay iteration failed.")
                End Try
            End While
        End Using
    End Function
End Class
```

---

## 4. Tick Loops with `PeriodicTimer` vs `Task.Delay`

Prefer `PeriodicTimer` (`.NET 6+`) over `while (!ct.IsCancellationRequested) { ... await Task.Delay(...); }`:
- `PeriodicTimer` does not allocate timer callbacks per tick and **never overlaps executions**—if a batch takes 8 seconds on a 5-second period, the next tick fires immediately once without spawning concurrent overlapping runs.
- Always wrap `PeriodicTimer` in `using` / `Using` so unmanaged timer resources release deterministically.

---

## 5. Producer-Consumer Backpressure with `System.Threading.Channels`

Never fire-and-forget work from an HTTP controller via `_ = Task.Run(...)`:
- Unbounded `Task.Run` drops in-flight work silently during recycles, loses DI scopes (`ObjectDisposedException` on `HttpContext`/`DbContext`), and causes OutOfMemory crashes under traffic spikes.
- Instead, enqueue an immutable command DTO into a **bounded `Channel<TWorkItem>`** consumed by a `BackgroundService`:

```csharp
// Registration: Bounded capacity applies backpressure instead of OOM!
builder.Services.AddSingleton(_ => Channel.CreateBounded<GeneratePdfCommand>(
    new BoundedChannelOptions(capacity: 500)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = false,
        SingleWriter = false
    }));
```

- In the consumer `BackgroundService`, read via `await foreach (var cmd in channel.Reader.ReadAllAsync(stoppingToken))` and create an `AsyncServiceScope` per item. For durable mission-critical work that must survive process crashes, persist a DB Outbox row or enqueue to RabbitMQ/Azure Service Bus/Hangfire rather than relying solely on in-memory channels.

---

## 6. Windows Services: Modern `UseWindowsService()` & Legacy `ServiceBase` (C# & VB.NET)

### Modern .NET (`net8.0+` with `Microsoft.Extensions.Hosting.WindowsServices`)
```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "Contoso.InventorySync";
});
builder.Services.AddHostedService<InventorySyncWorker>();
await builder.Build().RunAsync();
```
- Runs identically as an interactive console app during local `F5` debugging and as a Windows Service under `services.msc` (`sc.exe create Contoso.InventorySync binPath= "C:\Services\InventorySync.exe"`).
- **Working Directory Trap:** Under Windows Service Control Manager (SCM), `Environment.CurrentDirectory` defaults to `C:\Windows\System32`! Always resolve relative file paths via `AppContext.BaseDirectory` (`HostApplicationBuilder` sets `ContentRootPath` automatically when `AddWindowsService` is called, whereas manual `File.ReadAllText("config.json")` will fail without `AppContext.BaseDirectory`).

### Legacy `.NET Framework 4.x` `ServiceBase` (C# & VB.NET)
In `.NET Framework 4.7.2`/`4.8` Windows Services inheriting `System.ServiceProcess.ServiceBase`:
1. **Never block `OnStart`:** SCM enforces a strict ~30-second startup timeout (Error 1053). Start a `CancellationTokenSource`-driven background `Task` and return from `OnStart` within 1-2 seconds.
2. **Coordinate Graceful `OnStop`:** Cancel `_cts.Cancel()`, call `RequestAdditionalTime(15000)` if draining in-flight transactions, and wait boundedly (`_workerTask.Wait(TimeSpan.FromSeconds(12))`) inside `OnStop` (the one valid non-UI synchronous boundary because `ServiceBase.OnStop` is synchronous!).
3. **Support Console Dual-Mode:** In `Main(string[] args)` / `Sub Main(args As String())`, check `If Environment.UserInteractive Then` so developers can invoke `service.RunInteractive(args)` directly from Visual Studio without `InstallUtil.exe`.

---

## 7. Scheduled Jobs: Quartz.NET, Hangfire & Idempotency

- **At-Least-Once Execution Reality:** Timer drift, process restarts, and multi-node deployments mean every scheduled job **will eventually execute twice** for the same logical window.
- **Idempotency & Distributed Locking:**
  - Design SQL/API mutations around deterministic idempotency keys (` BillingPeriod + CustomerId ` unique constraint or upsert).
  - In multi-instance deployments, configure Quartz clustered ADO JobStore or `[DisableConcurrentExecution]` / Hangfire distributed SQL/Redis locks so two nodes do not bill the same invoice batch simultaneously.
  - Keep job payloads small: pass `{ InvoiceId: guid }` into Hangfire/Quartz job parameters, never serialized 5 MB entity graphs (which go stale before execution and bloat job storage tables).
