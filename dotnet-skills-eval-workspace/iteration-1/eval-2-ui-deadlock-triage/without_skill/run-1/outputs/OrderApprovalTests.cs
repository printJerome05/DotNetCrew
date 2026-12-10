#nullable enable

using System;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace OrderApprovalApp.Tests
{
    public sealed class OrderApprovalTests
    {
        [Fact]
        public void ApproveAsync_DoesNotCaptureSynchronizationContext_PreventingUiThreadDeadlock()
        {
            // Arrange
            var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 05, 10, 14, 30, 00, TimeSpan.Zero));
            var orderId = Guid.Parse("11111111-2222-3333-4444-555555555555");
            var responseGate = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            var handler = new StubHttpMessageHandler((request, ct) =>
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal($"/api/orders/{orderId:D}/approve", request.RequestUri?.AbsolutePath);
                return responseGate.Task;
            });

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://orders.example.test/")
            };
            var service = new OrderApprovalService(httpClient, fakeTime, TimeSpan.FromSeconds(15));

            var trackingContext = new TrackingSynchronizationContext();
            SynchronizationContext? previousContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(trackingContext);

            try
            {
                // Act
                // Start ApproveAsync while the non-pumping UI-like SynchronizationContext is active.
                // Because responseGate is incomplete, the await inside ApproveAsync genuinely suspends.
                Task<OrderApprovalResult> approvalTask = service.ApproveAsync(orderId);

                // Complete the HTTP response on a thread-pool thread while the caller thread blocks.
                // Without ConfigureAwait(false), the continuation would be posted to trackingContext and deadlock.
                _ = Task.Run(() => responseGate.TrySetResult(new HttpResponseMessage(HttpStatusCode.OK)));

                bool completedInTime = approvalTask.Wait(TimeSpan.FromSeconds(5));

                // Assert
                Assert.True(completedInTime, "ApproveAsync deadlocked while waiting for SynchronizationContext.");
                OrderApprovalResult result = approvalTask.Result;
                Assert.True(result.Approved);
                Assert.Equal(fakeTime.GetUtcNow(), result.ProcessedAtUtc);
                Assert.Equal(0, trackingContext.PostCount);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }
        }

        [Fact]
        public async Task ApproveAsync_WhenHttpRequestHangs_TimesOutDeterministicallyViaFakeTimeProvider()
        {
            // Arrange
            var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 05, 10, 15, 00, 00, TimeSpan.Zero));
            var orderId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
            var timeout = TimeSpan.FromSeconds(30);

            var handler = new StubHttpMessageHandler(async (_, ct) =>
            {
                // Simulate a stalled network call that only exits when canceled.
                var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));
                return await tcs.Task.ConfigureAwait(false);
            });

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://orders.example.test/")
            };
            var service = new OrderApprovalService(httpClient, fakeTime, timeout);

            // Act
            Task<OrderApprovalResult> approvalTask = service.ApproveAsync(orderId);

            // Just before the timeout elapses, the operation must still be in flight.
            fakeTime.Advance(TimeSpan.FromSeconds(29));
            Assert.False(approvalTask.IsCompleted);

            // Crossing the exact 30-second boundary fires the TimeProvider timer deterministically.
            fakeTime.Advance(TimeSpan.FromSeconds(1));

            // Assert
            TimeoutException ex = await Assert.ThrowsAsync<TimeoutException>(() => approvalTask);
            Assert.Contains(orderId.ToString("D"), ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task ApproveAsync_WhenCallerCancelsBeforeTimeout_ThrowsOperationCanceledException()
        {
            // Arrange
            var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 05, 10, 16, 00, 00, TimeSpan.Zero));
            var orderId = Guid.NewGuid();

            var handler = new StubHttpMessageHandler(async (_, ct) =>
            {
                var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));
                return await tcs.Task.ConfigureAwait(false);
            });

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://orders.example.test/")
            };
            var service = new OrderApprovalService(httpClient, fakeTime, TimeSpan.FromSeconds(30));
            using var callerCts = new CancellationTokenSource();

            // Act
            Task<OrderApprovalResult> approvalTask = service.ApproveAsync(orderId, callerCts.Token);
            fakeTime.Advance(TimeSpan.FromSeconds(5));
            callerCts.Cancel();

            // Assert: caller cancellation must NOT be misclassified as a TimeoutException.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => approvalTask);
        }

        [Fact]
        public async Task ApproveAsync_RecordsDeterministicUtcTimestampsFromFakeTimeProvider()
        {
            // Arrange
            var startTime = new DateTimeOffset(2026, 06, 01, 08, 15, 00, TimeSpan.Zero);
            var fakeTime = new FakeTimeProvider(startTime);
            var handler = new StubHttpMessageHandler((_, _) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://orders.example.test/")
            };
            var service = new OrderApprovalService(httpClient, fakeTime);

            // Act
            OrderApprovalResult first = await service.ApproveAsync(Guid.NewGuid());
            fakeTime.Advance(TimeSpan.FromMinutes(12));
            OrderApprovalResult second = await service.ApproveAsync(Guid.NewGuid());

            // Assert
            Assert.Equal(startTime, first.ProcessedAtUtc);
            Assert.Equal(startTime.AddMinutes(12), second.ProcessedAtUtc);
        }

        [Fact]
        public void OrderBadgeDialog_RepeatedOpenAndPaintCycles_DoesNotLeakGdiHandlesOrThrow()
        {
            // Arrange: Warm up GDI+ once so one-time runtime/font caches are excluded from the baseline.
            var orderId = Guid.NewGuid();
            using (var warmupDialog = new OrderBadgeDialog(orderId, "APPROVED"))
            using (var warmupBitmap = new Bitmap(340, 140))
            using (var warmupGraphics = Graphics.FromImage(warmupBitmap))
            {
                warmupDialog.RenderBadge(warmupGraphics, new Rectangle(0, 0, 340, 140));
            }

            uint gdiBefore = GetCurrentProcessGdiHandleCount();

            // Act: Exercise 60 full dialog lifecycle + multi-repaint cycles (2x the reported 30-open crash point).
            const int dialogOpens = 60;
            const int paintsPerOpen = 10;

            for (int open = 0; open < dialogOpens; open++)
            {
                using var dialog = new OrderBadgeDialog(orderId, open % 2 == 0 ? "APPROVED" : "REJECTED");
                using var surface = new Bitmap(340, 140);
                using var graphics = Graphics.FromImage(surface);

                for (int paint = 0; paint < paintsPerOpen; paint++)
                {
                    dialog.RenderBadge(graphics, new Rectangle(0, 0, 340, 140));
                }
            }

            uint gdiAfter = GetCurrentProcessGdiHandleCount();

            // Assert: Without disposal, 600 paints * 2+ objects would leak >1,200 GDI handles.
            // With cached + disposed GDI+ objects, net handle growth must remain negligible.
            if (OperatingSystem.IsWindows())
            {
                long delta = (long)gdiAfter - gdiBefore;
                Assert.True(
                    delta <= 20,
                    $"Expected bounded GDI handle usage across {dialogOpens * paintsPerOpen} paints, but delta was {delta} (before={gdiBefore}, after={gdiAfter}).");
            }
        }

        [Fact]
        public void OrderBadgeDialog_AfterDispose_ThrowsObjectDisposedExceptionOnRender()
        {
            var dialog = new OrderBadgeDialog(Guid.NewGuid(), "APPROVED");
            dialog.Dispose();

            using var surface = new Bitmap(340, 140);
            using var graphics = Graphics.FromImage(surface);

            Assert.Throws<ObjectDisposedException>(() =>
                dialog.RenderBadge(graphics, new Rectangle(0, 0, 340, 140)));
        }

        private static uint GetCurrentProcessGdiHandleCount()
        {
            if (!OperatingSystem.IsWindows())
            {
                return 0;
            }

            const uint GR_GDIOBJECTS = 0;
            using Process currentProcess = Process.GetCurrentProcess();
            return GetGuiResources(currentProcess.Handle, GR_GDIOBJECTS);
        }

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

            public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                return _responder(request, cancellationToken);
            }
        }

        /// <summary>
        /// Simulates a single-threaded UI SynchronizationContext whose message pump is blocked.
        /// Any attempt to Post a continuation increments <see cref="PostCount"/> and intentionally
        /// does NOT run the callback, which would deadlock if ConfigureAwait(false) were missing.
        /// </summary>
        private sealed class TrackingSynchronizationContext : SynchronizationContext
        {
            private int _postCount;
            public int PostCount => Volatile.Read(ref _postCount);

            public override void Post(SendOrPostCallback d, object? state)
            {
                Interlocked.Increment(ref _postCount);
                // Intentionally never invokes `d` to mirror a UI thread blocked on .Result.
            }
        }
    }
}
