# Passive View MVP Form Starter Template (C# & VB.NET)

Copy this blueprint into `./scratch/` when planning a new WinForms dialog or refactoring a legacy "God Form" so View, Presenter, and Designer stay strictly separated.

## 1. View Contract & Presenter (Pure Class Library Testable)

```csharp
public interface IOrderApprovalView
{
    string OrderNumber { get; set; }
    decimal TotalAmount { get; set; }
    string ApprovalNotes { get; }
    bool IsBusy { set; }
    void SetFieldError(string fieldName, string message);
    void ClearErrors();
    void CloseWithSuccess();
}

public sealed class OrderApprovalPresenter(IOrderApprovalView view, IOrderService orderService)
{
    public async Task LoadAsync(Guid orderId, CancellationToken ct)
    {
        view.IsBusy = true;
        try
        {
            var dto = await orderService.GetSummaryAsync(orderId, ct);
            view.OrderNumber = dto.OrderNumber;
            view.TotalAmount = dto.TotalAmount;
        }
        finally
        {
            view.IsBusy = false;
        }
    }

    public async Task ApproveAsync(Guid orderId, CancellationToken ct)
    {
        view.ClearErrors();
        if (string.IsNullOrWhiteSpace(view.ApprovalNotes))
        {
            view.SetFieldError(nameof(IOrderApprovalView.ApprovalNotes), "Approval notes are required.");
            return;
        }

        view.IsBusy = true;
        try
        {
            await orderService.ApproveAsync(orderId, view.ApprovalNotes.Trim(), ct);
            view.CloseWithSuccess();
        }
        finally
        {
            view.IsBusy = false;
        }
    }
}
```

## 2. Form Checklist Before Editing `*.Designer.*`
- [ ] `Form` class is the **first class** declared in `FrmOrderApproval.cs` / `FrmOrderApproval.vb`.
- [ ] Public runtime properties on the `Form` carry `[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]` and `[Browsable(false)]`.
- [ ] `TableLayoutPanel` / `FlowLayoutPanel` replaces hardcoded coordinates; `AutoScaleMode = Font` matches project baseline.
- [ ] `TabIndex` sequence is consecutive (`0..N`), `AcceptButton` = `btnApprove`, `CancelButton` = `btnCancel` (`CausesValidation = false`), `AutoValidate = EnableAllowFocusChange`.
- [ ] `CancellationTokenSource` is canceled in `OnFormClosing` and disposed in `Dispose(bool disposing)`.
- [ ] `InitializeComponent()` contains **zero** `if`/`for`/`Select Case`/DB/HTTP calls (`Test-WinFormsDesignerSafety.ps1` passes with `0` issues).
