# `web-frontend-agent` — Distilled Rules (`<= 120` lines hard cap)

## Architecture & View Binding
- Bind Razor `@model` and Blazor forms to dedicated ViewModels/InputModels, never directly to EF Core persistence entities.
- Declare required numeric, enum, `Guid`, and `DateOnly` form inputs as nullable (`Guid?`, `DateOnly?`) alongside `[Required]` so default `0`/`Guid.Empty` values cannot bypass model validation.
- Repopulate dropdown `SelectListItem` collections whenever returning an invalid `View(vm)` from a POST controller action, and use Post-Redirect-Get (`PRG`) on successful mutations.
- Never inject `DbContext` into `.cshtml` Partial Views or long-lived Blazor `InteractiveServer` components; use `ViewComponent` for async MVC sub-views and `IDbContextFactory<T>` per action in Interactive Server circuits.

## Security & Asset Hygiene
- Protect every mutating `<form method="post">` via Tag Helper routing (`asp-controller`/`asp-action`), `@Html.AntiForgeryToken()`, or Blazor `<AntiforgeryToken />` (`<EditForm Enhance>`).
- Treat `@Html.Raw(...)` and `(MarkupString)` as XSS sinks—rely on default Razor encoding unless rendering output cleaned by an allowlist HTML sanitizer.
- Eliminate inline `onclick=` / `onsubmit=` attributes so strict Content Security Policy (`CSP`) headers remain enforceable.
- Always include `asp-append-version="true"` (or `.NET 9/10` `@Assets[...]`) on local stylesheet, script, and static image tags.

## Blazor Render Modes (`.NET 8/9/10`)
- Default read-mostly pages to Static SSR (plus `[StreamRendering]` for slow queries); scope `InteractiveServer`, `InteractiveWebAssembly`, or `InteractiveAuto` to interactive islands.
- Initialize `[SupplyParameterFromForm]` models with null-coalescing assignment (`Input ??= new();`) in `OnInitialized` so posted form values are never overwritten.
- Guard `IJSObjectReference.DisposeAsync()` inside `try { ... } catch (JSDisconnectedException) { }` to prevent unhandled circuit teardown errors.

## Visual Craft & WCAG 2.2 AA Accessibility
- Prototype complex multi-pane screens, responsive tables, and token scales in `./scratch/` from `./assets/ui-prototype-starter.html` before modifying production views.
- Implement all 5 component states: Loading skeleton, Empty (zero records vs zero filter matches), Populated (`tabular-nums` on currency/IDs), Validation/Server Error (`role="alert"`), and Submitting/Disabled.
- Pair every visible `<input>`, `<select>`, and `<textarea>` with a programmatic `<label>` (`for` or `asp-for`), supply intentional `alt` attributes on every `<img>`, and preserve visible `:focus-visible` rings.
