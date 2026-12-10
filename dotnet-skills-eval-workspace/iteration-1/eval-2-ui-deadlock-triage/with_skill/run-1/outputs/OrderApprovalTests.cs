#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using OrderManagement.Desktop.Approval;
using Xunit;

namespace OrderManagement.Desktop.Approval.Tests;

public sealed class OrderApprovalTests
{
    private static readonly DateTimeOffset FixedStartUtc =
        new(2026, 3, 15, 14, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task ApproveSelectedOrderAsync_OnSingleThreadSyncContext_CompletesWithoutDeadlockAndUpdatesViewOnUiThread()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        var httpResponseGate = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var handler = new StubHttpMessageHandler((_, _) => httpResponseGate.Task);
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://orders.internal/") };
        var service = new OrderApprovalService(httpClient, fakeTime, TimeSpan.FromSeconds(15));

        var fakeView = new FakeOrderApprovalView { SelectedOrderId = 4201 };
        var fakeDialogs = new FakeUserDialogService();
        var presenter = new OrderApprovalPresenter(fakeView, service, fakeDialogs);

        // Act: Run presenter inside a dedicated single-thread SynchronizationContext pump
        // that faithfully replicates WindowsFormsSynchronizationContext without needing an HWND.
        using var pump = new SingleThreadSyncContextPump();

        Task approvalTask = pump.RunAsync(async () =>
        {
            int uiThreadId = Environment.CurrentManagedThreadId;

            Task pendingApproval = presenter.ApproveSelectedOrderAsync(CancellationToken.None);

            // Button must be disabled immediately on the UI thread to prevent double-submit re-entrancy.
            Assert.False(fakeView.IsApproveEnabled);
            Assert.Equal("Approving order #4201...", fakeView.StatusText);

            // Simulate HTTP completion arriving from a ThreadPool worker 250ms later on FakeTimeProvider.
            fakeTime.Advance(TimeSpan.FromMilliseconds(250));
            httpResponseGate.SetResult(new HttpResponseMessage(HttpStatusCode.OK));

            await pendingApproval;

            // Verify continuation resumed on the exact single UI thread.
            Assert.Equal(uiThreadId, Environment.CurrentManagedThreadId);
        });

        await approvalTask.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        DateTimeOffset expectedTimestamp = FixedStartUtc.AddMilliseconds(250);
        Assert.True(fakeView.IsApproveEnabled);
        Assert.Equal("Order #4201 approved at 2026-03-15 14:30:00 UTC.", fakeView.StatusText);
        Assert.Single(fakeDialogs.ShownBadges);
        Assert.Equal((4201, expectedTimestamp), fakeDialogs.ShownBadges[0]);
        Assert.Empty(fakeDialogs.ShownErrors);
    }

    [Fact]
    public async Task ApproveSelectedOrderAsync_WhenHttpExceedsTimeout_CancelsDeterministicallyViaFakeTimeProvider()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        var requestStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var handler = new StubHttpMessageHandler(async (_, ct) =>
        {
            requestStarted.TrySetResult(true);
            var neverCompletes = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using var reg = ct.Register(() => neverCompletes.TrySetCanceled(ct));
            return await neverCompletes.Task;
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://orders.internal/") };
        var service = new OrderApprovalService(httpClient, fakeTime, requestTimeout: TimeSpan.FromSeconds(10));

        var fakeView = new FakeOrderApprovalView { SelectedOrderId = 5502 };
        var fakeDialogs = new FakeUserDialogService();
        var presenter = new OrderApprovalPresenter(fakeView, service, fakeDialogs);

        // Act: Start approval and advance FakeTimeProvider past the 10-second timeout in < 1ms (zero real sleep).
        Task approvalTask = presenter.ApproveSelectedOrderAsync(CancellationToken.None);
        await requestStarted.Task;

        fakeTime.Advance(TimeSpan.FromSeconds(10));
        await approvalTask;

        // Assert
        Assert.True(fakeView.IsApproveEnabled);
        Assert.Equal("Order approval request timed out. Please try again.", fakeView.StatusText);
        Assert.Empty(fakeDialogs.ShownBadges);
        Assert.Single(fakeDialogs.ShownErrors);
        Assert.Equal("Approval Timeout", fakeDialogs.ShownErrors[0].Title);
    }

    [Fact]
    public async Task ApproveSelectedOrderAsync_WhenFormClosesMidFlight_CancelsAndSkipsDisposedViewUpdates()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        var requestStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var handler = new StubHttpMessageHandler(async (_, ct) =>
        {
            requestStarted.TrySetResult(true);
            var gate = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using var reg = ct.Register(() => gate.TrySetCanceled(ct));
            return await gate.Task;
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://orders.internal/") };
        var service = new OrderApprovalService(httpClient, fakeTime);

        var fakeView = new FakeOrderApprovalView { SelectedOrderId = 7703 };
        var fakeDialogs = new FakeUserDialogService();
        var presenter = new OrderApprovalPresenter(fakeView, service, fakeDialogs);

        using var formCts = new CancellationTokenSource();

        // Act: Simulate user closing the Form while HTTP POST is still in flight.
        Task approvalTask = presenter.ApproveSelectedOrderAsync(formCts.Token);
        await requestStarted.Task;

        fakeView.IsViewDisposed = true;
        formCts.Cancel();
        await approvalTask;

        // Assert: Disposed view is never mutated post-cancellation and no dialogs are shown.
        Assert.Equal("Approving order #7703...", fakeView.StatusText);
        Assert.False(fakeView.IsApproveEnabled);
        Assert.Empty(fakeDialogs.ShownBadges);
        Assert.Empty(fakeDialogs.ShownErrors);
    }

    [Fact]
    public async Task ApproveSelectedOrderAsync_WhenServerReturnsFailure_ShowsStatusWithoutBadgeAndReEnablesButton()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent("Order already approved")
            }));

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://orders.internal/") };
        var service = new OrderApprovalService(httpClient, fakeTime);

        var fakeView = new FakeOrderApprovalView { SelectedOrderId = 8804 };
        var fakeDialogs = new FakeUserDialogService();
        var presenter = new OrderApprovalPresenter(fakeView, service, fakeDialogs);

        // Act
        await presenter.ApproveSelectedOrderAsync(CancellationToken.None);

        // Assert
        Assert.True(fakeView.IsApproveEnabled);
        Assert.Equal("Approval rejected (HTTP 409): Order already approved", fakeView.StatusText);
        Assert.Empty(fakeDialogs.ShownBadges);
        Assert.Empty(fakeDialogs.ShownErrors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task ApproveAsync_InvalidOrderId_ThrowsArgumentOutOfRangeException(int invalidOrderId)
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://orders.internal/") };
        var service = new OrderApprovalService(httpClient, fakeTime);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.ApproveAsync(invalidOrderId, CancellationToken.None));
    }

    [Fact]
    public void ApprovalBadgeDialog_RepeatedPaintAndDispose30Times_DoesNotLeakGdiHandles()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(FixedStartUtc);
        const int openCycles = 35;
        const int paintsPerOpen = 10;

        using var offscreenSurface = new Bitmap(320, 140);
        using var graphics = Graphics.FromImage(offscreenSurface);

        // Warm up GDI+ static caches before sampling baseline handle count.
        using (var warmup = new ApprovalBadgeDialog(1, fakeTime.GetUtcNow()))
        {
            warmup.PaintBadge(graphics, new Rectangle(0, 0, 320, 140));
        }

        uint baselineGdiHandles = GuiHandleProbe.GetCurrentGdiHandleCount();

        // Act: Simulate 35 modal dialog open/paint/dispose cycles (350 OnPaint executions).
        for (int i = 0; i < openCycles; i++)
        {
            fakeTime.Advance(TimeSpan.FromSeconds(1));

            using var dialog = new ApprovalBadgeDialog(1000 + i, fakeTime.GetUtcNow());
            for (int p = 0; p < paintsPerOpen; p++)
            {
                dialog.PaintBadge(graphics, new Rectangle(0, 0, 320, 140));
            }
        }

        uint postCyclesGdiHandles = GuiHandleProbe.GetCurrentGdiHandleCount();

        // Assert: With deterministic disposal, GDI handle growth stays tightly bounded
        // (an undisposed Font+SolidBrush+Pen per paint would leak 1,050+ handles here).
        long delta = (long)postCyclesGdiHandles - baselineGdiHandles;
        Assert.InRange(delta, -50, 50);
    }

    private sealed class FakeOrderApprovalView : IOrderApprovalView
    {
        public int SelectedOrderId { get; set; } = 1;
        public bool IsApproveEnabled { get; set; } = true;
        public string StatusText { get; set; } = "Ready";
        public bool IsViewDisposed { get; set; }
    }

    private sealed class FakeUserDialogService : IUserDialogService
    {
        public List<(int OrderId, DateTimeOffset ApprovedAtUtc)> ShownBadges { get; } = new();
        public List<(string Title, string Message)> ShownErrors { get; } = new();

        public void ShowApprovalBadge(int orderId, DateTimeOffset approvedAtUtc) =>
            ShownBadges.Add((orderId, approvedAtUtc));

        public void ShowError(string title, string message) =>
            ShownErrors.Add((title, message));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _responder(request, cancellationToken);
    }

    /// <summary>
    /// Headless single-thread SynchronizationContext pump simulating WindowsFormsSynchronizationContext.
    /// Uses TaskCompletionSource without any blocking .Wait()/.Result calls.
    /// </summary>
    private sealed class SingleThreadSyncContextPump : IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();
        private readonly Thread _uiThread;
        private readonly PumpSynchronizationContext _syncContext;

        public SingleThreadSyncContextPump()
        {
            _syncContext = new PumpSynchronizationContext(_queue);
            _uiThread = new Thread(PumpLoop)
            {
                IsBackground = true,
                Name = "TestSingleThreadUiPump"
            };
            _uiThread.Start();
        }

        public Task RunAsync(Func<Task> work)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            _syncContext.Post(_ => _ = ExecuteAsync(), null);
            return tcs.Task;

            async Task ExecuteAsync()
            {
                try
                {
                    await work();
                    tcs.TrySetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }
        }

        private void PumpLoop()
        {
            SynchronizationContext.SetSynchronizationContext(_syncContext);
            try
            {
                foreach ((SendOrPostCallback callback, object? state) in _queue.GetConsumingEnumerable())
                {
                    callback(state);
                }
            }
            catch (ObjectDisposedException)
            {
                // Clean pump teardown.
            }
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _uiThread.Join(TimeSpan.FromSeconds(2));
            _queue.Dispose();
        }

        private sealed class PumpSynchronizationContext : SynchronizationContext
        {
            private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue;

            public PumpSynchronizationContext(
                BlockingCollection<(SendOrPostCallback Callback, object? State)> queue)
            {
                _queue = queue;
            }

            public override void Post(SendOrPostCallback d, object? state)
            {
                if (!_queue.IsAddingCompleted)
                {
                    _queue.Add((d, state));
                }
            }
        }
    }

    private static class GuiHandleProbe
    {
        private const uint GrGdiObjects = 0;

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        public static uint GetCurrentGdiHandleCount()
        {
            if (!OperatingSystem.IsWindows())
            {
                return 0;
            }

            using var process = System.Diagnostics.Process.GetCurrentProcess();
            return GetGuiResources(process.Handle, GrGdiObjects);
        }
    }
}
