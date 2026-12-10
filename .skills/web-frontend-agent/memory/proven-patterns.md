# `web-frontend-agent` — Proven Patterns Library

## 1. HTMX Progressive Table Swap + Full-Page Fallback in ASP.NET Core MVC

Allows fast partial filtering and sorting without duplicating markup or breaking `F5` browser refreshes:

```csharp
[HttpGet]
public async Task<IActionResult> Index([FromQuery] InvoiceFilterQuery filter, CancellationToken ct)
{
    var vm = await _readService.GetInvoicePageAsync(filter, ct);
    if (Request.Headers.ContainsKey("HX-Request"))
    {
        return PartialView("_InvoiceLedgerTable", vm);
    }
    return View(vm);
}
```

```cshtml
<form asp-controller="Invoices" asp-action="Index" method="get"
      hx-get="@Url.Action("Index", "Invoices")"
      hx-target="#ledger-results"
      hx-push-url="true"
      hx-indicator="#ledger-loading">
    <label for="status-filter" class="form-label">Status</label>
    <select id="status-filter" name="Status" asp-items="Model.StatusOptions" class="form-select"></select>
    <button type="submit" class="btn btn-secondary">Apply</button>
</form>

<div id="ledger-results" aria-live="polite">
    <partial name="_InvoiceLedgerTable" model="Model" />
</div>
```

---

## 2. Safe Blazor `IJSObjectReference` Module Wrapper (`JSDisconnectedException` Safe)

Prevents unhandled exceptions in server logs when users close browser tabs during an active SignalR circuit:

```csharp
public async ValueTask DisposeAsync()
{
    if (_jsModule is null) return;
    try
    {
        await _jsModule.DisposeAsync();
    }
    catch (JSDisconnectedException)
    {
        // Expected when SignalR circuit closes before server disposal completes.
    }
}
```
