#nullable enable

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OrderManagement.Desktop.Approval;

/// <summary>
/// Immutable result returned by <see cref="IOrderApprovalService"/>.
/// </summary>
public sealed record OrderApprovalResult(
    int OrderId,
    bool IsApproved,
    DateTimeOffset ProcessedAtUtc,
    string StatusMessage);

/// <summary>
/// Non-UI backend/library contract for order approval HTTP requests.
/// </summary>
public interface IOrderApprovalService
{
    Task<OrderApprovalResult> ApproveAsync(int orderId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Passive-View abstraction so <see cref="OrderApprovalPresenter"/> can be unit-tested
/// headlessly without instantiating Win32 HWNDs or modal message boxes.
/// </summary>
public interface IOrderApprovalView
{
    int SelectedOrderId { get; }
    bool IsApproveEnabled { get; set; }
    string StatusText { get; set; }
    bool IsViewDisposed { get; }
}

/// <summary>
/// Abstraction for modal UI dialogs and error prompts so CI tests never hang on MessageBox/ShowDialog.
/// </summary>
public interface IUserDialogService
{
    void ShowApprovalBadge(int orderId, DateTimeOffset approvedAtUtc);
    void ShowError(string title, string message);
}

/// <summary>
/// Library-layer HTTP approval service.
/// Uses ConfigureAwait(false) on EVERY await to prevent capturing caller SynchronizationContexts
/// and injects TimeProvider for deterministic timeouts and UTC timestamps.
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
        _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(15);

        if (_requestTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestTimeout),
                _requestTimeout,
                "Request timeout must be strictly positive.");
        }
    }

    public async Task<OrderApprovalResult> ApproveAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(orderId);

        // Bind timeout to injected TimeProvider so tests advance time deterministically with FakeTimeProvider.
        using var timeoutCts = new CancellationTokenSource(_requestTimeout, _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCts.Token);

        var payload = new { OrderId = orderId, RequestedAtUtc = _timeProvider.GetUtcNow() };

        // ConfigureAwait(false) on EVERY await in the library layer prevents SynchronizationContext capture
        // even if an earlier await completes synchronously.
        using HttpResponseMessage response = await _httpClient
            .PostAsJsonAsync($"api/orders/{orderId}/approve", payload, linkedCts.Token)
            .ConfigureAwait(false);

        DateTimeOffset processedAtUtc = _timeProvider.GetUtcNow();

        if (response.IsSuccessStatusCode)
        {
            return new OrderApprovalResult(
                OrderId: orderId,
                IsApproved: true,
                ProcessedAtUtc: processedAtUtc,
                StatusMessage: $"Order #{orderId} approved at {processedAtUtc:yyyy-MM-dd HH:mm:ss} UTC.");
        }

        string serverDetail = await response.Content
            .ReadAsStringAsync(linkedCts.Token)
            .ConfigureAwait(false);

        string message = string.IsNullOrWhiteSpace(serverDetail)
            ? $"Approval rejected (HTTP {(int)response.StatusCode})."
            : $"Approval rejected (HTTP {(int)response.StatusCode}): {serverDetail}";

        return new OrderApprovalResult(
            OrderId: orderId,
            IsApproved: false,
            ProcessedAtUtc: processedAtUtc,
            StatusMessage: message);
    }
}

/// <summary>
/// Headless Passive-View MVP presenter coordinating async approval workflow safely on the UI context.
/// Intentionally omits ConfigureAwait(false) so continuations resume on the UI SynchronizationContext
/// before mutating view properties.
/// </summary>
public sealed class OrderApprovalPresenter
{
    private readonly IOrderApprovalView _view;
    private readonly IOrderApprovalService _service;
    private readonly IUserDialogService _dialogService;

    public OrderApprovalPresenter(
        IOrderApprovalView view,
        IOrderApprovalService service,
        IUserDialogService dialogService)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
    }

    public async Task ApproveSelectedOrderAsync(CancellationToken cancellationToken)
    {
        if (_view.IsViewDisposed || !_view.IsApproveEnabled)
        {
            return;
        }

        int orderId = _view.SelectedOrderId;
        _view.IsApproveEnabled = false;
        _view.StatusText = $"Approving order #{orderId}...";

        try
        {
            // Keep default ConfigureAwait(true) so UI updates resume on WindowsFormsSynchronizationContext.
            OrderApprovalResult result = await _service.ApproveAsync(orderId, cancellationToken);

            if (_view.IsViewDisposed)
            {
                return;
            }

            _view.StatusText = result.StatusMessage;

            if (result.IsApproved)
            {
                _dialogService.ShowApprovalBadge(result.OrderId, result.ProcessedAtUtc);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Form closed or user explicitly cancelled in-flight approval; exit cleanly without throwing.
            if (!_view.IsViewDisposed)
            {
                _view.StatusText = "Order approval cancelled.";
            }
        }
        catch (OperationCanceledException)
        {
            // Timed out via TimeProvider-backed request timeout CTS.
            if (!_view.IsViewDisposed)
            {
                const string timeoutMessage = "Order approval request timed out. Please try again.";
                _view.StatusText = timeoutMessage;
                _dialogService.ShowError("Approval Timeout", timeoutMessage);
            }
        }
        catch (Exception ex)
        {
            if (!_view.IsViewDisposed)
            {
                _view.StatusText = "Order approval failed.";
                _dialogService.ShowError("Approval Error", ex.Message);
            }
        }
        finally
        {
            if (!_view.IsViewDisposed)
            {
                _view.IsApproveEnabled = true;
            }
        }
    }
}

/// <summary>
/// WinForms dialog implementation wrapping modal ShowDialog() in deterministic using blocks.
/// </summary>
public sealed class WinFormsUserDialogService : IUserDialogService
{
    private readonly IWin32Window _owner;

    public WinFormsUserDialogService(IWin32Window owner)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
    }

    public void ShowApprovalBadge(int orderId, DateTimeOffset approvedAtUtc)
    {
        // Modal Form.ShowDialog() does NOT auto-dispose on close; always wrap in using!
        using var dialog = new ApprovalBadgeDialog(orderId, approvedAtUtc);
        dialog.ShowDialog(_owner);
    }

    public void ShowError(string title, string message)
    {
        MessageBox.Show(_owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}

/// <summary>
/// Fixed WinForms Order Approval screen.
/// Uses async void ONLY at the top-level UI event handler wrapped in try/catch,
/// cancels in-flight async work in OnFormClosing, and guards all post-await UI access.
/// </summary>
public partial class OrderApprovalForm : Form, IOrderApprovalView
{
    private readonly CancellationTokenSource _formCts = new();
    private readonly OrderApprovalPresenter _presenter;

    private Button btnApprove = null!;
    private Label lblStatus = null!;

    public OrderApprovalForm(
        IOrderApprovalService service,
        IUserDialogService? dialogService = null,
        int selectedOrderId = 1001)
    {
        SelectedOrderId = selectedOrderId;
        InitializeComponent();

        btnApprove.Click += btnApprove_Click;
        _presenter = new OrderApprovalPresenter(
            this,
            service ?? throw new ArgumentNullException(nameof(service)),
            dialogService ?? new WinFormsUserDialogService(this));
    }

    public int SelectedOrderId { get; set; }

    public bool IsApproveEnabled
    {
        get => btnApprove.Enabled;
        set
        {
            if (!IsDisposed && !Disposing)
            {
                btnApprove.Enabled = value;
            }
        }
    }

    public string StatusText
    {
        get => lblStatus.Text;
        set
        {
            if (!IsDisposed && !Disposing)
            {
                lblStatus.Text = value;
            }
        }
    }

    public bool IsViewDisposed => IsDisposed || Disposing;

    /// <summary>
    /// Pure Visual Studio Designer-serializable initialization (zero control flow or I/O).
    /// </summary>
    private void InitializeComponent()
    {
        btnApprove = new Button();
        lblStatus = new Label();
        SuspendLayout();

        btnApprove.Name = "btnApprove";
        btnApprove.Text = "&Approve Order";
        btnApprove.TabIndex = 0;
        btnApprove.AutoSize = true;
        btnApprove.Dock = DockStyle.Top;
        btnApprove.Padding = new Padding(12, 8, 12, 8);

        lblStatus.Name = "lblStatus";
        lblStatus.Text = "Ready";
        lblStatus.TabIndex = 1;
        lblStatus.AutoSize = true;
        lblStatus.Dock = DockStyle.Fill;
        lblStatus.Padding = new Padding(12);

        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 140);
        Controls.Add(lblStatus);
        Controls.Add(btnApprove);
        AcceptButton = btnApprove;
        Name = "OrderApprovalForm";
        Text = "Order Approval";

        ResumeLayout(false);
        PerformLayout();
    }

    // Permitted async void boundary: top-level WinForms event handler wrapped in try/catch.
    private async void btnApprove_Click(object? sender, EventArgs e)
    {
        try
        {
            await _presenter.ApproveSelectedOrderAsync(_formCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Form closing cancelled in-flight approval cleanly.
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "Unexpected Approval Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _formCts.Cancel();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            btnApprove.Click -= btnApprove_Click;
            _formCts.Cancel();
            _formCts.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// Custom badge modal dialog with deterministic GDI+ resource disposal inside OnPaint.
/// Eliminates the 10,000 GDI handle exhaustion ("A generic error occurred in GDI+") crash.
/// </summary>
public sealed class ApprovalBadgeDialog : Form
{
    private readonly int _orderId;
    private readonly DateTimeOffset _approvedAtUtc;

    public ApprovalBadgeDialog(int orderId, DateTimeOffset approvedAtUtc)
    {
        _orderId = orderId;
        _approvedAtUtc = approvedAtUtc;

        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(320, 140);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        DoubleBuffered = true;
        Text = $"Order #{orderId} Approved";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        PaintBadge(e.Graphics, ClientRectangle);
    }

    /// <summary>
    /// Internal rendering entry point enabling deterministic headless paint/disposal verification.
    /// Every dynamically created Font, SolidBrush, Pen, and StringFormat is deterministically
    /// disposed via using statements; e.Graphics and stock Brushes/Pens are never disposed.
    /// </summary>
    internal void PaintBadge(Graphics graphics, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(graphics);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle badgeRect = Rectangle.Inflate(bounds, -16, -24);
        if (badgeRect.Width <= 0 || badgeRect.Height <= 0)
        {
            return;
        }

        using var badgeBrush = new SolidBrush(Color.FromArgb(22, 163, 74));
        using var borderPen = new Pen(Color.FromArgb(21, 128, 61), 2f);
        using var titleFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Point);
        using var detailFont = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        using var textBrush = new SolidBrush(Color.White);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        graphics.FillRectangle(badgeBrush, badgeRect);
        graphics.DrawRectangle(borderPen, badgeRect);

        var titleRect = new RectangleF(badgeRect.X, badgeRect.Y + 10, badgeRect.Width, badgeRect.Height * 0.45f);
        var detailRect = new RectangleF(badgeRect.X, badgeRect.Y + (badgeRect.Height * 0.50f), badgeRect.Width, badgeRect.Height * 0.40f);

        graphics.DrawString($"APPROVED #{_orderId}", titleFont, textBrush, titleRect, format);
        graphics.DrawString($"{_approvedAtUtc:yyyy-MM-dd HH:mm:ss} UTC", detailFont, textBrush, detailRect, format);
    }
}
