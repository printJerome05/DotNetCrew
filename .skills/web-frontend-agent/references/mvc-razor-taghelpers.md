# ASP.NET Core MVC Razor Views, Tag Helpers & Progressive Enhancement

## Table of Contents
1. [ViewModel Architecture vs. Domain Entities](#1-viewmodel-architecture-vs-domain-entities)
2. [Built-In & Custom Tag Helpers](#2-built-in--custom-tag-helpers)
3. [Partial Views vs. ViewComponents](#3-partial-views-vs-viewcomponents)
4. [Antiforgery Defense (`CSRF`) Across Forms & AJAX/HTMX](#4-antiforgery-defense-csrf-across-forms--ajaxhtmx)
5. [Model Validation & Unobtrusive Feedback](#5-model-validation--unobtrusive-feedback)
6. [Progressive Enhancement with HTMX & Alpine.js](#6-progressive-enhancement-with-htmx--alpinejs)
7. [Static Assets, Bundling & Cache-Busting](#7-static-assets-bundling--cache-busting)
8. [Legacy ASP.NET MVC 5 (`.NET Framework 4.x`) Compatibility Notes](#8-legacy-aspnet-mvc-5-net-framework-4x-compatibility-notes)

---

## 1. ViewModel Architecture vs. Domain Entities

Never bind `@model` directly to an EF Core or ADO.NET persistence entity:
- **Over-Posting (`Mass Assignment`) Prevention:** Binding a POST action directly to an `Order` or `AppUser` entity allows attackers to inject form fields like `IsAdmin=true` or `ApprovedByUserId=1` if `[Bind]` exclusions are forgotten.
- **Render-Time Disposal Safety:** Razor views execute *after* controller actions return. Accessing an uninitialized navigation property on an entity triggers either `ObjectDisposedException` or synchronous lazy-loading N+1 queries on the request thread.

### Recommended Pattern: Read Projection + Input Model Split
Separate read-only screen state from form input binding cleanly (or compose them on a page ViewModel):

```csharp
public sealed class InvoiceEditPageViewModel
{
    public required InvoiceFormInput Input { get; init; }
    public required IReadOnlyList<SelectListItem> AvailableTerms { get; init; }
    public required string InvoiceNumberDisplay { get; init; }
    public required decimal CurrentBalance { get; init; }
}

public sealed class InvoiceFormInput
{
    [HiddenInput]
    public Guid Id { get; set; }

    [HiddenInput]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    [Required(ErrorMessage = "Select a customer account.")]
    [Display(Name = "Customer Account")]
    public Guid? CustomerId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Due Date")]
    public DateOnly? DueDate { get; set; }

    [Range(typeof(decimal), "0.01", "9999999.99", ErrorMessage = "Enter an amount above zero.")]
    [Display(Name = "Invoice Amount")]
    public decimal Amount { get; set; }
}
```

> **Nullable Value Types on Required Form Inputs:** Always declare required date/numeric/enum inputs as nullable (`DateOnly?`, `int?`, `Guid?`) alongside `[Required]`. Non-nullable `int` or `Guid` defaults to `0` or `Guid.Empty` during model binding, bypassing `[Required]` unless `[BindRequired]` or explicit range checks are added.

---

## 2. Built-In & Custom Tag Helpers

Ensure `_ViewImports.cshtml` activates built-in Tag Helpers once at the `Views/` root:

```cshtml
@using MyCompany.Web.Models
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
@addTagHelper *, MyCompany.Web
```

### High-Value Tag Helper Idioms
- **Routing (`<a>` and `<form>`):** Prefer `asp-controller`, `asp-action`, `asp-area`, and `asp-route-id` over hardcoded `href="/Orders/Details/@item.Id"` strings. Tag Helpers honor route table changes, area prefixes, and virtual directory sub-paths (`PathBase` in IIS) automatically.
- **Form Controls:** Bind `<label asp-for="Input.DueDate">`, `<input asp-for="Input.DueDate">`, `<select asp-for="Input.CustomerId" asp-items="Model.AvailableTerms">`, and `<span asp-validation-for="Input.DueDate">`. This keeps `id`, `name`, `type`, `data-val-*`, and `for` attributes synchronized without manual string matching.
- **Environment Gating:** Use `<environment include="Development">` vs `<environment exclude="Development">` for unminified debug diagnostics vs production bundles.

```cshtml
<form asp-controller="Invoices" asp-action="Edit" asp-route-id="@Model.Input.Id" method="post" novalidate>
    <input asp-for="Input.Id" />
    <input asp-for="Input.RowVersion" />

    <div asp-validation-summary="ModelOnly" class="alert alert-danger" role="alert"></div>

    <div class="form-field">
        <label asp-for="Input.CustomerId" class="form-label"></label>
        <select asp-for="Input.CustomerId" asp-items="Model.AvailableTerms" class="form-select">
            <option value="">-- Choose Customer --</option>
        </select>
        <span asp-validation-for="Input.CustomerId" class="field-error"></span>
    </div>

    <div class="form-field">
        <label asp-for="Input.DueDate" class="form-label"></label>
        <input asp-for="Input.DueDate" class="form-control" />
        <span asp-validation-for="Input.DueDate" class="field-error"></span>
    </div>

    <button type="submit" class="btn btn-primary" data-submitting-text="Saving...">
        Save Invoice
    </button>
</form>
```

### Authoring Clean Custom Tag Helpers
When UI patterns repeat across dozens of views (such as semantic status badges or currency cells), encapsulate them in a testable C# `TagHelper` rather than copy-pasting fragile `switch` blocks across `.cshtml` files:

```csharp
[HtmlTargetElement("status-badge")]
public sealed class StatusBadgeTagHelper : TagHelper
{
    public InvoiceStatus Status { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        var (cssModifier, label) = Status switch
        {
            InvoiceStatus.Paid => ("badge-success", "Paid"),
            InvoiceStatus.Overdue => ("badge-danger", "Overdue"),
            InvoiceStatus.PendingApproval => ("badge-warning", "Pending Approval"),
            _ => ("badge-neutral", "Draft")
        };

        output.Attributes.SetAttribute("class", $"status-badge {cssModifier}");
        output.Content.SetContent(label);
    }
}
```

### Layout Sections & Script Ordering
- Declare `@await RenderSectionAsync("Styles", required: false)` inside `<head>` and `@await RenderSectionAsync("Scripts", required: false)` immediately before `</body>` in `_Layout.cshtml`.
- Remember that `@section Scripts { ... }` **only** works in full Views—Razor ignores `@section` blocks inside Partial Views and ViewComponents! Load component-specific ES modules via `type="module"` (`defer` + deduplicated by browser URL) or orchestrate initialization via unobtrusive `data-*` attributes on the document.

---

## 3. Partial Views vs. ViewComponents

| Capability | `<partial name="_Row" model="item" />` | `@await Component.InvokeAsync("CartSummary")` / `<vc:cart-summary />` |
| :--- | :--- | :--- |
| **Data Source** | Passed strictly from parent `ViewData` / `@model` | Injects its own services/repositories via DI (`InvokeAsync`) |
| **Async I/O Allowed?** | **Never** — partials are pure markup templates | **Yes** — `InvokeAsync` runs async queries cleanly |
| **Ideal Use Case** | Table rows, shared form field groups, modal shells | Nav notification badges, tenant switchers, contextual sidebars |
| **Unit Testability** | Requires Razor view rendering host | Directly unit-testable C#/VB class returning `IViewComponentResult` |

**Rule of Thumb:** Never inject `@inject ApplicationDbContext Db` inside a `.cshtml` Partial View or Layout to run ad-hoc queries. Extract a `ViewComponent` instead so data fetching stays async, testable, and cacheable.

---

## 4. Antiforgery Defense (`CSRF`) Across Forms & AJAX/HTMX

1. **Tag Helper `<form>`:** Any `<form method="post">` that includes `asp-controller`, `asp-action`, `asp-page`, or `asp-antiforgery="true"` automatically injects the hidden `__RequestVerificationToken` input.
2. **Plain HTML `<form method="post" action="...">`:** Does **NOT** run the Form Tag Helper unless `asp-antiforgery="true"` is added! Either convert `action="..."` to `asp-controller`/`asp-action` or explicitly place `@Html.AntiForgeryToken()` inside the `<form>`.
3. **Controller Enforcement:** Register `[AutoValidateAntiforgeryToken]` globally in `AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))` or apply `[ValidateAntiForgeryToken]` on every `[HttpPost]`, `[HttpPut]`, `[HttpPatch]`, and `[HttpDelete]` MVC action.
4. **AJAX / `fetch` / HTMX Requests:** Expose the request token via `@inject Microsoft.AspNetCore.Antiforgery.IAntiforgery Antiforgery` in `_Layout.cshtml` (`meta name="csrf-token"`) and configure `RequestVerificationToken` in request headers (`options.HeaderName = "RequestVerificationToken"`).

---

## 5. Model Validation & Unobtrusive Feedback

- Pair client-side validation (`jquery-validation-unobtrusive` or `aspnet-client-validation` lightweight zero-jQuery library) with server-side `if (!ModelState.IsValid) return View(vm);`. Client validation is a UX convenience; server validation is the security boundary.
- Always repopulate dropdown `SelectListItem` collections when returning an invalid `View(vm)` from a POST action—HTML forms only post the selected value, not the list of `<option>` items!
- Follow **PRG (Post-Redirect-Get)** on success (`return RedirectToAction(nameof(Details), new { id });` with `TempData["StatusMessage"]`) so pressing `F5` in the browser never re-submits a financial or state-changing POST.

---

## 6. Progressive Enhancement with HTMX & Alpine.js

Modern ASP.NET Core MVC shines when paired with `HTMX` for partial server HTML swaps without full SPA complexity:
- Detect `Request.Headers.ContainsKey("HX-Request")` in controller actions to return `PartialView("_InvoiceTableBody", model)` for partial swaps while still returning the full `View("Index", model)` on direct URL navigation or `F5` refresh.
- Attach the antiforgery token once on `document.body` so every `hx-post` / `hx-delete` inherits CSRF protection automatically:

```html
<body hx-headers='{"RequestVerificationToken": "@Antiforgery.GetAndStoreTokens(Context).RequestToken"}'>
```

- Use `hx-indicator="#table-spinner"` and `hx-disabled-elt="this"` on action buttons to eliminate double-clicks and provide immediate visual feedback during network roundtrips.

---

## 7. Static Assets, Bundling & Cache-Busting

- In ASP.NET Core 6/7/8, always append `asp-append-version="true"` to local CSS, JS, and static image tags so ASP.NET Core computes a SHA-256 content hash query string (`?v=...`):
  ```cshtml
  <link rel="stylesheet" href="~/css/site.css" asp-append-version="true" />
  <script src="~/js/invoices.js" asp-append-version="true" defer></script>
  ```
- In `.NET 9 / .NET 10` projects using `app.MapStaticAssets()`, fingerprinted compile-time assets resolve via `@Assets["~/css/site.css"]` with pre-compressed Brotli/Gzip delivery.
- Scope view-specific styles using Razor CSS isolation (`Views/Invoices/Index.cshtml.css`) and ensure `<link rel="stylesheet" href="~/MyCompany.Web.styles.css" asp-append-version="true" />` is present in `_Layout.cshtml`.

---

## 8. Legacy ASP.NET MVC 5 (`.NET Framework 4.x`) Compatibility Notes

When working in non-SDK `.NET Framework 4.7.2 / 4.8` repositories (`System.Web.Mvc`, `.cshtml` or VB.NET `.vbhtml`):
- Tag Helpers (`asp-for`, `asp-action`) **do not exist** in MVC 5! Use strongly-typed HTML Helpers (`@Html.LabelFor(m => m.DueDate)`, `@Html.EditorFor(...)`, `@Html.ValidationMessageFor(...)`, `@using (Html.BeginForm("Edit", "Invoices", FormMethod.Post)) { @Html.AntiForgeryToken() ... }`).
- In VB.NET `.vbhtml` views, remember VB lambda syntax (`@Html.TextBoxFor(Function(m) m.CustomerName, New With {.class = "form-control"})`) and explicit `@Code ... End Code` blocks.
- Static cache-busting uses `System.Web.Optimization` (`@Styles.Render("~/Content/css")`, `@Scripts.Render("~/bundles/app")`) configured in `App_Start/BundleConfig.cs` or `BundleConfig.vb`.
