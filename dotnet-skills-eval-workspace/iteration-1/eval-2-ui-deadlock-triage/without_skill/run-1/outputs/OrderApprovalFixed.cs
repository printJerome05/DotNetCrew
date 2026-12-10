#nullable enable

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OrderApprovalApp
{
    /// <summary>
    /// Represents the outcome of an order approval request.
    /// </summary>
    public sealed record OrderApprovalResult(
        bool Approved,
        DateTimeOffset ProcessedAtUtc,
        string Message);

    /// <summary>
    /// Abstraction for approving orders over HTTP.
    /// </summary>
    public interface IOrderApprovalService
    {
        Task<OrderApprovalResult> ApproveAsync(Guid orderId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// HTTP-backed order approval service that avoids SynchronizationContext capture
    /// and uses an injected <see cref="TimeProvider"/> for deterministic timeouts and timestamps.
    /// </summary>
    public sealed class OrderApprovalService : IOrderApprovalService
    {
        private readonly HttpClient _httpClient;
        private readonly TimeProvider _timeProvider;
        private readonly TimeSpan _requestTimeout;

        public OrderApprovalService(
            HttpClient httpClient,
            TimeProvider? timeProvider = null,
            TimeSpan? requestTimeout = null)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _timeProvider = timeProvider ?? TimeProvider.System;
            _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(30);

            if (_requestTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requestTimeout),
                    "Request timeout must be greater than zero.");
            }
        }

        public async Task<OrderApprovalResult> ApproveAsync(
            Guid orderId,
            CancellationToken cancellationToken = default)
        {
            if (orderId == Guid.Empty)
            {
                throw new ArgumentException("Order ID must not be empty.", nameof(orderId));
            }

            // Tie the timeout to the injected TimeProvider so unit tests can advance time deterministically.
            using var timeoutCts = new CancellationTokenSource(_requestTimeout, _timeProvider);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token);

            try
            {
                // ConfigureAwait(false) prevents capturing a WinForms/WPF SynchronizationContext,
                // eliminating UI-thread re-entry dependencies in library code.
                using var response = await _httpClient
                    .PostAsync($"api/orders/{orderId:D}/approve", content: null, linkedCts.Token)
                    .ConfigureAwait(false);

                var processedAt = _timeProvider.GetUtcNow();

                if (response.IsSuccessStatusCode)
                {
                    return new OrderApprovalResult(
                        Approved: true,
                        ProcessedAtUtc: processedAt,
                        Message: $"Order {orderId:D} approved.");
                }

                return new OrderApprovalResult(
                    Approved: false,
                    ProcessedAtUtc: processedAt,
                    Message: $"Approval rejected by server ({(int)response.StatusCode} {response.ReasonPhrase}).");
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"Approval request for order {orderId:D} timed out after {_requestTimeout.TotalSeconds:0.##} seconds.");
            }
        }
    }

    /// <summary>
    /// Fixed WinForms order approval screen:
    /// - Uses async/await end-to-end (never .Result / .Wait() on the UI thread).
    /// - Guards against button re-entrancy, handles cancellation on form close, and catches all exceptions safely.
    /// - Disposes modal dialogs deterministically via using blocks.
    /// </summary>
    public sealed class OrderApprovalForm : Form
    {
        private readonly IOrderApprovalService _service;
        private readonly Guid _orderId;
        private readonly Button _btnApprove;
        private readonly Button _btnShowBadge;
        private readonly Label _lblStatus;

        private CancellationTokenSource? _approvalCts;
        private bool _isApproving;
        private string _lastBadgeStatus = "Pending";

        public OrderApprovalForm(IOrderApprovalService service, Guid orderId)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _orderId = orderId;

            Text = "Order Approval";
            ClientSize = new Size(420, 160);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            _lblStatus = new Label
            {
                Text = $"Order {_orderId:D} ready for approval.",
                AutoSize = false,
                Bounds = new Rectangle(16, 16, 388, 48)
            };

            _btnApprove = new Button
            {
                Text = "Approve Order",
                Bounds = new Rectangle(16, 84, 140, 34)
            };
            _btnApprove.Click += btnApprove_Click;

            _btnShowBadge = new Button
            {
                Text = "View Status Badge",
                Bounds = new Rectangle(172, 84, 150, 34)
            };
            _btnShowBadge.Click += btnShowBadge_Click;

            Controls.Add(_lblStatus);
            Controls.Add(_btnApprove);
            Controls.Add(_btnShowBadge);
        }

        // async void is strictly reserved for top-level UI event handlers and MUST wrap all logic in try/catch/finally.
        private async void btnApprove_Click(object? sender, EventArgs e)
        {
            if (_isApproving)
            {
                return;
            }

            _isApproving = true;
            _btnApprove.Enabled = false;
            _lblStatus.Text = "Submitting approval...";

            _approvalCts?.Dispose();
            _approvalCts = new CancellationTokenSource();

            try
            {
                // Await without blocking the WinForms message pump; resumes on the UI SynchronizationContext.
                OrderApprovalResult result = await _service.ApproveAsync(_orderId, _approvalCts.Token);

                if (IsDisposed || !IsHandleCreated)
                {
                    return;
                }

                _lastBadgeStatus = result.Approved ? "APPROVED" : "REJECTED";
                _lblStatus.Text = $"{result.Message} ({result.ProcessedAtUtc:u})";
            }
            catch (TimeoutException ex)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    _lblStatus.Text = ex.Message;
                }
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    _lblStatus.Text = "Approval canceled.";
                }
            }
            catch (HttpRequestException ex)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    _lblStatus.Text = $"Network error during approval: {ex.Message}";
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    _lblStatus.Text = $"Unexpected error: {ex.Message}";
                }
            }
            finally
            {
                _isApproving = false;
                if (!IsDisposed && IsHandleCreated)
                {
                    _btnApprove.Enabled = true;
                }
            }
        }

        private void btnShowBadge_Click(object? sender, EventArgs e)
        {
            // Modal WinForms dialogs are NOT automatically disposed after ShowDialog(); always wrap in using.
            using var badgeDialog = new OrderBadgeDialog(_orderId, _lastBadgeStatus);
            badgeDialog.ShowDialog(this);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _approvalCts?.Cancel();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _approvalCts?.Cancel();
                _approvalCts?.Dispose();
                _approvalCts = null;
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Fixed custom badge dialog that eliminates GDI+ handle leaks:
    /// - Reuses cached Font, SolidBrush, and Pen instances instead of allocating per OnPaint call.
    /// - Uses `using` for any per-paint transient objects (GraphicsPath, StringFormat).
    /// - Deterministically disposes all owned GDI+ handles in Dispose(bool).
    /// </summary>
    public sealed class OrderBadgeDialog : Form
    {
        private readonly string _badgeTitle;
        private readonly string _badgeSubtitle;

        // Owned GDI+ resources allocated once per dialog instance and released in Dispose(bool).
        private Font? _titleFont;
        private Font? _subtitleFont;
        private SolidBrush? _badgeBackgroundBrush;
        private SolidBrush? _badgeTextBrush;
        private Pen? _badgeBorderPen;

        public OrderBadgeDialog(Guid orderId, string statusText)
        {
            _badgeTitle = string.IsNullOrWhiteSpace(statusText) ? "PENDING" : statusText.ToUpperInvariant();
            _badgeSubtitle = $"Order: {orderId:D}";

            Text = "Order Status Badge";
            ClientSize = new Size(340, 140);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true;

            InitializeGdiResources();
        }

        private void InitializeGdiResources()
        {
            Color fillColor = _badgeTitle == "APPROVED"
                ? Color.FromArgb(22, 163, 74)
                : Color.FromArgb(51, 65, 85);

            _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point);
            _subtitleFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            _badgeBackgroundBrush = new SolidBrush(fillColor);
            _badgeTextBrush = new SolidBrush(Color.White);
            _badgeBorderPen = new Pen(Color.FromArgb(30, 41, 59), 2f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RenderBadge(e.Graphics, ClientRectangle);
        }

        /// <summary>
        /// Draws the badge onto the supplied <see cref="Graphics"/> surface without leaking GDI+ handles.
        /// Exposed internally/publicly so automated tests can stress-test painting deterministically.
        /// </summary>
        public void RenderBadge(Graphics graphics, Rectangle bounds)
        {
            if (graphics is null)
            {
                throw new ArgumentNullException(nameof(graphics));
            }

            if (_titleFont is null ||
                _subtitleFont is null ||
                _badgeBackgroundBrush is null ||
                _badgeTextBrush is null ||
                _badgeBorderPen is null)
            {
                throw new ObjectDisposedException(nameof(OrderBadgeDialog));
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var badgeRect = Rectangle.Inflate(bounds, -16, -16);
            if (badgeRect.Width <= 0 || badgeRect.Height <= 0)
            {
                return;
            }

            // Per-paint transient GDI+ objects are strictly scoped with `using`.
            using GraphicsPath path = CreateRoundedRectanglePath(badgeRect, radius: 12);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            graphics.FillPath(_badgeBackgroundBrush, path);
            graphics.DrawPath(_badgeBorderPen, path);

            var titleRect = new RectangleF(badgeRect.X, badgeRect.Y + 14, badgeRect.Width, badgeRect.Height * 0.48f);
            var subtitleRect = new RectangleF(badgeRect.X, badgeRect.Y + badgeRect.Height * 0.54f, badgeRect.Width, badgeRect.Height * 0.34f);

            graphics.DrawString(_badgeTitle, _titleFont, _badgeTextBrush, titleRect, format);
            graphics.DrawString(_badgeSubtitle, _subtitleFont, _badgeTextBrush, subtitleRect, format);
        }

        private static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, int radius)
        {
            int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont?.Dispose();
                _titleFont = null;

                _subtitleFont?.Dispose();
                _subtitleFont = null;

                _badgeBackgroundBrush?.Dispose();
                _badgeBackgroundBrush = null;

                _badgeTextBrush?.Dispose();
                _badgeTextBrush = null;

                _badgeBorderPen?.Dispose();
                _badgeBorderPen = null;
            }

            base.Dispose(disposing);
        }
    }
}
