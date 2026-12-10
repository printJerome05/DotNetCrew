# Blazor Render Modes, Circuit State & SPA BFF Integration (`.NET 8 / 9 / 10`)

## Table of Contents
1. [Blazor Web App Render Mode Decision Matrix](#1-blazor-web-app-render-mode-decision-matrix)
2. [Parameter Serialization & Render-Mode Boundaries](#2-parameter-serialization--render-mode-boundaries)
3. [Prerendering, Persistent Component State & Streaming](#3-prerendering-persistent-component-state--streaming)
4. [Interactive Server Circuit Memory & Reconnection Safety](#4-interactive-server-circuit-memory--reconnection-safety)
5. [Forms, Validation & Antiforgery in Blazor](#5-forms-validation--antiforgery-in-blazor)
6. [Safe JavaScript Interop & `IAsyncDisposable`](#6-safe-javascript-interop--iasyncdisposable)
7. [React / Angular / Vue SPAs with `.NET` BFF & Typed `HttpClient`](#7-react--angular--vue-spas-with-net-bff--typed-httpclient)

---

## 1. Blazor Web App Render Mode Decision Matrix

In `.NET 8/9/10` Blazor Web Apps, render modes are chosen per-page or per-component rather than locking the entire app into one model:

| Render Mode | Where Code Runs | Best Fit | Watch Outs |
| :--- | :--- | :--- | :--- |
| **Static SSR (Default)** | Server HTTP request/response only; zero SignalR circuit or WASM payload | Dashboards, read-heavy detail pages, login/account pages, SEO routes | `@onclick` C# delegates do **not** fire! Use `<EditForm Enhance>`, links, or interactive child islands |
| **Streaming Rendering (`[StreamRendering]`)** | Server HTTP chunked response | Static SSR pages waiting on slow DB/API queries | Render an immediate skeleton placeholder while `Task` awaits |
| **`InteractiveServer`** | Stateful SignalR circuit on server | Internal enterprise CRUD, grids needing direct service access & secret safety | Every open tab holds server RAM; guard circuit state size & handle network disconnects |
| **`InteractiveWebAssembly`** | Browser `.wasm` runtime | Offline-capable tools, heavy client canvas/math, high-concurrency public UIs | Cannot touch `DbContext` or server secrets directly; requires HTTP API calls & initial `.wasm` download |
| **`InteractiveAuto`** | Server circuit on 1st visit while `.wasm` caches in background; WASM on subsequent visits | Public + SaaS portals needing instant first load *and* client offload | Component **must** live in the `.Client` project and work identically over HTTP abstractions on both server and browser |

> **Avoid Global Root Interactivity Unless Intentional:** Placing `@rendermode="InteractiveServer"` on `<Routes />` in `App.razor` forces Static SSR pages (including OIDC/Identity cookie login pages that must set `HttpContext.Response.Cookies`) into a SignalR circuit where `HttpContext` is `null` or read-only! Keep `<Routes />` static or inspect `[ExcludeFromInteractiveRouting]` on cookie-mutating routes.

---

## 2. Parameter Serialization & Render-Mode Boundaries

When a Static SSR parent renders a child component marked `@rendermode InteractiveWebAssembly` or `@rendermode InteractiveAuto`:
- All `[Parameter]` values crossing that boundary are serialized into HTML comments via `System.Text.Json`.
- **Allowed:** Primitives (`Guid`, `int`, `string`, `DateOnly`), simple immutable DTO records (`IReadOnlyList<OrderSummaryDto>`).
- **Forbidden across SSR -> WASM boundary:** `EventCallback<T>`, `RenderFragment` (`ChildContent`), EF Core tracked entities with circular navigation graphs, `Stream`, or service delegates.

```razor
@* Parent Static SSR Page (OrdersPage.razor) *@
@page "/orders/{OrderId:guid}"
@attribute [StreamRendering]

<h1>Order Overview</h1>

@if (_summary is null)
{
    <div class="skeleton-panel" aria-busy="true">Loading order details...</div>
}
else
{
    @* Pass a clean JSON-serializable DTO across the InteractiveAuto boundary *@
    <OrderLineEditor OrderId="@OrderId" InitialLines="@_summary.Lines" @rendermode="InteractiveAuto" />
}
```

---

## 3. Prerendering, Persistent Component State & Streaming

Interactive components prerender on the server by default, then initialize *again* once the SignalR circuit or WebAssembly runtime connects—causing a "double fetch" flash if `OnInitializedAsync` hits the database/API twice!

### Eliminating Double-Fetch with `[SupplyParameterFromPersistentComponentState]` (`.NET 10`) or `PersistentComponentState` (`.NET 8/9`)

```csharp
// .NET 8 / 9 compatible PersistentComponentState pattern
@implements IDisposable
@inject PersistentComponentState ApplicationState
@inject IOrderReadService OrderService

@code {
    private IReadOnlyList<OrderRowDto>? _orders;
    private PersistingComponentStateSubscription _subscription;

    protected override async Task OnInitializedAsync()
    {
        _subscription = ApplicationState.RegisterOnPersisting(PersistOrders);

        if (!ApplicationState.TryTakeFromJson<IReadOnlyList<OrderRowDto>>(nameof(_orders), out var restored))
        {
            _orders = await OrderService.GetRecentOrdersAsync();
        }
        else
        {
            _orders = restored;
        }
    }

    private Task PersistOrders()
    {
        ApplicationState.PersistAsJson(nameof(_orders), _orders);
        return Task.CompletedTask;
    }

    public void Dispose() => _subscription.Dispose();
}
```

*(In `.NET 10`, decorate `[PersistentState]` directly on component properties to eliminate manual `PersistentComponentState` boilerplate.)*

---

## 4. Interactive Server Circuit Memory & Reconnection Safety

1. **DbContext Lifetime in Interactive Server:** A SignalR circuit can stay alive for hours—far longer than an HTTP request! **Never** inject a scoped `ApplicationDbContext` directly into a long-lived Interactive Server component; concurrent UI events on the same circuit will throw `InvalidOperationException: A second operation was started on this context instance` and tracked entities will accumulate unboundedly. Inject `IDbContextFactory<ApplicationDbContext>` and create short-lived `await using var db = await DbFactory.CreateDbContextAsync(ct);` per user action.
2. **Bound Render Tree Size & Virtualization:** Rendering `5,000` table rows inside Interactive Server balloons diffing latency and circuit heap memory. Use `<Virtualize ItemsProvider="LoadRowsAsync" ItemSize="44" OverscanCount="6">` or server-side paged projections (`Skip`/`Take`).
3. **Event Unsubscription:** If a component subscribes to a scoped/singleton state notifier (`StateContainer.OnChange += HandleChange`), always unsubscribe in `Dispose()` and marshal cross-thread notifications via `await InvokeAsync(StateHasChanged)`.
4. **Custom Reconnect Modal:** Customize `#components-reconnect-modal` in `.NET 8/9/10` so users see a branded, non-jarring banner when laptops wake from sleep rather than an unstyled white overlay.

---

## 5. Forms, Validation & Antiforgery in Blazor

### Static SSR Enhanced Form (`<EditForm Enhance>`)
Requires `[SupplyParameterFromForm]` AND an explicit `FormName` (unique per form on the page):

```razor
<EditForm Model="Input" OnValidSubmit="SaveAsync" FormName="UpdateCustomerProfile" Enhance>
    <DataAnnotationsValidator />
    <ValidationSummary class="alert alert-danger" />

    <div class="field-group">
        <label for="display-name">Display Name</label>
        <InputText id="display-name" @bind-Value="Input.DisplayName" class="form-control" />
        <ValidationMessage For="() => Input.DisplayName" />
    </div>

    <button type="submit" class="btn btn-primary">Update Profile</button>
</EditForm>

@code {
    [SupplyParameterFromForm(FormName = "UpdateCustomerProfile")]
    private ProfileInputModel? Input { get; set; }

    protected override void OnInitialized() => Input ??= new();
}
```

> **Critical Pitfall:** In Static SSR, `OnInitialized` runs *before* form binding ONLY if `Input` is initialized with `??=`! Writing `Input = new();` unconditionally overwrites the posted form values on submit! Always use `Input ??= new();`.

---

## 6. Safe JavaScript Interop & `IAsyncDisposable`

- Never call `IJSRuntime.InvokeAsync` during `OnInitializedAsync` when prerendering is enabled (`InvalidOperationException: JavaScript interop calls cannot be issued at this time`). Defer DOM JS calls to `OnAfterRenderAsync(bool firstRender)` inside `if (firstRender)`.
- Load isolated ES modules (`./Components/Pages/ChartCard.razor.js`) via `IJSObjectReference` and guard disposal against `JSDisconnectedException`:

```csharp
@implements IAsyncDisposable
@inject IJSRuntime JS

@code {
    private IJSObjectReference? _module;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _module = await JS.InvokeAsync<IJSObjectReference>("import", "./Components/ChartCard.razor.js");
            await _module.InvokeVoidAsync("mountChart", _canvasElement);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Circuit already disconnected when browser tab closed; safe to ignore.
            }
        }
    }
}
```

---

## 7. React / Angular / Vue SPAs with `.NET` BFF & Typed `HttpClient`

When a workspace pairs an ASP.NET Core backend (`Microsoft.AspNetCore.SpaProxy` or YARP reverse proxy) with a React, Angular, or Vue frontend:
1. **Prefer the BFF Cookie Pattern Over `localStorage` JWTs:** Store OIDC/OAuth tokens server-side in an encrypted `HttpOnly`, `Secure`, `SameSite=Strict` ASP.NET Core session cookie and forward bearer tokens upstream via YARP or typed `HttpClient` handlers. Never store raw access/refresh tokens in `window.localStorage` where any XSS gadget can exfiltrate them.
2. **Consume RFC 9457 `ProblemDetails` Uniformly:** Map ASP.NET Core `ValidationProblemDetails` (`status: 400`, `errors: { fieldName: ["..."] }`) directly onto form field validation states in React Hook Form / Angular Reactive Forms / VeeValidate, while displaying `traceId` in a copyable support footer on `500` errors.
3. **Sync TypeScript Types from OpenAPI:** Generate TypeScript interfaces from the `.NET` OpenAPI document (`Microsoft.AspNetCore.OpenApi` / Swashbuckle) rather than hand-maintaining duplicate request/response models that drift out of sync.
