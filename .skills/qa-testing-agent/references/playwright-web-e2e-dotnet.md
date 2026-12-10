# End-to-End Web UI Testing in .NET with `Microsoft.Playwright`

## Table of Contents
1. [Hosting ASP.NET Core MVC & Blazor Under Real Kestrel Ports for Playwright](#1-hosting-aspnet-core-mvc--blazor-under-real-kestrel-ports-for-playwright)
2. [Accessible Role & Label Locators Over Brittle CSS / XPath Selectors](#2-accessible-role--label-locators-over-brittle-css--xpath-selectors)
3. [Blazor Interactive Server & WebAssembly Hydration Synchronization](#3-blazor-interactive-server--webassembly-hydration-synchronization)
4. [Fast Authentication Storage-State Reuse & Antiforgery Safety](#4-fast-authentication-storage-state-reuse--antiforgery-safety)
5. [Zero-Flake Web-First Assertions & Failure Trace Viewer Artifacts (`.zip`)](#5-zero-flake-web-first-assertions--failure-trace-viewer-artifacts-zip)

---

## 1. Hosting ASP.NET Core MVC & Blazor Under Real Kestrel Ports for Playwright

### Critical Architectural Nuance: `TestServer` In-Memory Pipe != Real TCP Socket!
`WebApplicationFactory<Program>` by default starts an **in-memory `TestServer`** without binding a TCP loopback port. `HttpClient` created via `factory.CreateClient()` works in memory, **but an external Chromium/Firefox/WebKit browser launched by `Microsoft.Playwright` requires a real `http://127.0.0.1:<port>` TCP socket!**

On `.NET 8/9/10`, bind Kestrel dynamically to port `0` (`http://127.0.0.1:0`—OS assigns an unused ephemeral port with zero port-collision flakiness!) inside a custom fixture:

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

public sealed class KestrelPlaywrightFactory : WebApplicationFactory<Program>
{
    private IHost? _kestrelHost;
    public string ServerAddress { get; private set; } = "";

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // 1. Create standard TestServer host so WebApplicationFactory internals stay happy
        IHost testHost = builder.Build();

        // 2. Configure real Kestrel listener on ephemeral loopback port 127.0.0.1:0
        builder.ConfigureWebHost(webHostBuilder => webHostBuilder.UseKestrel().UseUrls("http://127.0.0.1:0"));
        _kestrelHost = builder.Build();
        _kestrelHost.Start();

        var server = _kestrelHost.Services.GetRequiredService<IServer>();
        var addresses = server.Features.Get<IServerAddressesFeature>()!;
        ServerAddress = addresses.Addresses.First();

        testHost.Start();
        return testHost;
    }

    protected override void Dispose(bool disposing)
    {
        _kestrelHost?.Dispose();
        base.Dispose(disposing);
    }
}
```

### Browser Binary Prerequisite Check
Before running Playwright tests on a fresh machine or CI runner, ensure browser binaries exist by building the E2E project first and invoking the generated PowerShell installer once:
```powershell
pwsh .\bin\Debug\net8.0\playwright.ps1 install chromium --with-deps
# On Windows PowerShell 5.1 (when pwsh is not installed):
powershell -ExecutionPolicy Bypass -File .\bin\Debug\net8.0\playwright.ps1 install chromium
```

---

## 2. Accessible Role & Label Locators Over Brittle CSS / XPath Selectors

Never write `page.Locator("div.card-body > form > div:nth-child(3) > input.btn-primary")`! Styling refactors (Tailwind utility tweaks, Bootstrap grid wrappers) shatter CSS-hierarchy selectors while leaving user behavior intact.

Prioritize Playwright's **accessibility-tree locators**, which simultaneously verify semantic HTML & screen-reader usability:

| Element Kind | Preferred `Microsoft.Playwright` Locator | Razor / Blazor Markup Requirement |
| :--- | :--- | :--- |
| **Buttons & Submit Controls** | `page.GetByRole(AriaRole.Button, new() { Name = "Approve Invoice" })` | `<button type="submit">Approve Invoice</button>` (or `aria-label` on icon-only buttons) |
| **Form Inputs (`<input>`, `<select>`, `<textarea>`)** | `page.GetByLabel("Purchase Order Number")` | `<label asp-for="PoNumber">Purchase Order Number</label>` linked via `for`/`id` |
| **Navigation Links** | `page.GetByRole(AriaRole.Link, new() { Name = "Accounts Payable" })` | `<a asp-controller="Payables">Accounts Payable</a>` |
| **Validation / Status Banners** | `page.GetByRole(AriaRole.Alert)` | `<div role="alert" asp-validation-summary="ModelOnly"></div>` |
| **Data Table Rows Scoping** | `page.GetByRole(AriaRole.Row).Filter(new() { HasText = "INV-2026-0042" })` | Scopes `row.GetByRole(AriaRole.Button, new() { Name = "Void" })` to the exact invoice row! |
| **Complex Custom Widgets Only** | `page.GetByTestId("ledger-split-grid")` | Fallback `data-testid="..."` ONLY when semantic ARIA roles cannot disambiguate |

---

## 3. Blazor Interactive Server & WebAssembly Hydration Synchronization

### The #1 Source of Flaky Blazor Playwright Tests ("Click Lost During Prerender!")
In `.NET 8/9/10` Blazor Web Apps (`InteractiveServer`, `InteractiveWebAssembly`, or `InteractiveAuto` with prerendering enabled):
1. The initial HTTP response renders **static prerendered HTML** immediately—so `GetByRole(AriaRole.Button, new() { Name = "Add Line" })` is **visible in the DOM right away**!
2. However, `blazor.web.js` is still establishing the SignalR WebSocket circuit (or downloading `.wasm` bundles).
3. If Playwright clicks `"Add Line"` during that 80-400 ms window before interactive event handlers attach, **the click does nothing** and the test times out waiting for the modal!

### Deterministic Blazor Readiness Strategies
1. **Wait for Network / Circuit Readiness Signal (`data-interactive-ready="true"`):**
   In interactive Blazor layouts/forms, flip a lightweight marker inside `OnAfterRender(bool firstRender)` when `RendererInfo.IsInteractive` (`.NET 9+`) or `firstRender` fires:
   ```razor
   <div data-interactive-ready="@(_hydrated ? "true" : "false")">
       @Body
   </div>
   @code {
       private bool _hydrated;
       protected override void OnAfterRender(bool firstRender)
       {
           if (firstRender) { _hydrated = true; StateHasChanged(); }
       }
   }
   ```
   Then in Playwright, await `await Expect(page.Locator("[data-interactive-ready='true']")).ToBeAttachedAsync();` before clicking interactive controls!
2. **Never Disable `[ValidateAntiForgeryToken]` in MVC / Razor Pages E2E Tests:** Let Playwright load the real GET form page, fill inputs, and click Submit—verifying that hidden `__RequestVerificationToken` fields and `SameSite` cookies work together end-to-end!

---

## 4. Fast Authentication Storage-State Reuse & Antiforgery Safety

Logging in through the UI login form + password hashing (`PBKDF2`/`Argon2`) before **every** E2E test wastes 1-2 seconds per test.
- Perform one real UI login inside your xUnit `IAsyncLifetime.InitializeAsync()` fixture, save cookies/storage to `./scratch/playwright-auth-admin.json` via:
  ```csharp
  await context.StorageStateAsync(new BrowserContextStorageStateOptions
  {
      Path = authStatePath
  });
  ```
- Create a fresh, isolated `IBrowserContext` per test (`await browser.NewContextAsync(new() { StorageStatePath = authStatePath })`) in **< 10 ms**, reserving the full UI login flow exclusively for dedicated `AuthenticationFlowE2ETests`!

---

## 5. Zero-Flake Web-First Assertions & Failure Trace Viewer Artifacts (`.zip`)

### Web-First `Expect(...)` vs Instantaneous `IsVisibleAsync()` Trap
```csharp
// FLAKY BUG: IsVisibleAsync() checks the DOM at a single instant and returns false immediately before AJAX/SignalR finishes!
Assert.True(await page.GetByText("Invoice #1049 posted").IsVisibleAsync());

// DETERMINISTIC: Expect(...) polls & auto-retries intelligently up to timeout (default 5000ms), succeeding in ~30ms as soon as DOM updates!
await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Invoice #1049 posted");
```

### Always Capture Playwright Traces on Test Failure
Configure tracing per test context so any CI failure produces a complete time-travel `.zip` bundle (DOM snapshots before/after every click, console errors, network HAR payloads) inside `./scratch/traces/`:

```csharp
await context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true, Sources = true });
try
{
    // ... Execute E2E test steps ...
}
catch
{
    await context.Tracing.StopAsync(new() { Path = $".skills/qa-testing-agent/scratch/traces/{testName}.zip" });
    throw;
}
await context.Tracing.StopAsync(); // Discard trace when passing to keep disk clean
```
Inspect any captured trace interactively via `pwsh bin/Debug/net8.0/playwright.ps1 show-trace <path>.zip`.
