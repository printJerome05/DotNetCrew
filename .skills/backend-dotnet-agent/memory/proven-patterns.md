# `backend-dotnet-agent` — Proven Backend Patterns

## 1. Bounded `Channel<T>` + Scoped `BackgroundService` Consumer (.NET 8+)

Decouples spiky HTTP webhook/upload ingestion from downstream processing with explicit backpressure and safe per-item DI scoping:

```csharp
public sealed record ProcessInvoiceWebhookItem(Guid TenantId, Guid WebhookEventId);

public sealed class InvoiceWebhookWorker(
    ChannelReader<ProcessInvoiceWebhookItem> reader,
    IServiceScopeFactory scopeFactory,
    ILogger<InvoiceWebhookWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<IInvoiceWebhookHandler>();
                await handler.HandleAsync(item, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed processing webhook {WebhookEventId} for tenant {TenantId}",
                    item.WebhookEventId, item.TenantId);
            }
        }
    }
}
```

## 2. VB.NET `.NET Framework 4.8` Non-Blocking `ServiceBase` Skeleton

Prevents Windows SCM Error 1053 on startup and coordinates clean cancellation on service stop:

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.ServiceProcess
Imports System.Threading
Imports System.Threading.Tasks

Public Class EdiPollingService
    Inherits ServiceBase

    Private _cts As CancellationTokenSource
    Private _workerTask As Task

    Protected Overrides Sub OnStart(args As String())
        _cts = New CancellationTokenSource()
        _workerTask = Task.Run(Function() RunLoopAsync(_cts.Token))
    End Sub

    Protected Overrides Sub OnStop()
        If _cts IsNot Nothing Then
            _cts.Cancel()
            If _workerTask IsNot Nothing Then
                RequestAdditionalTime(15000)
                _workerTask.Wait(TimeSpan.FromSeconds(12))
            End If
            _cts.Dispose()
        End If
    End Sub

    Private Async Function RunLoopAsync(ct As CancellationToken) As Task
        While Not ct.IsCancellationRequested
            Try
                Await PollEdiInboxOnceAsync(ct).ConfigureAwait(False)
                Await Task.Delay(TimeSpan.FromSeconds(15), ct).ConfigureAwait(False)
            Catch ex As OperationCanceledException When ct.IsCancellationRequested
                Exit While
            Catch ex As Exception
                EventLog.WriteEntry("EdiPollingService iteration fault: " & ex.Message, System.Diagnostics.EventLogEntryType.Error)
                Await Task.Delay(TimeSpan.FromSeconds(10), ct).ConfigureAwait(False)
            End Try
        End While
    End Function

    Private Function PollEdiInboxOnceAsync(ct As CancellationToken) As Task
        Return Task.CompletedTask
    End Function
End Class
```
