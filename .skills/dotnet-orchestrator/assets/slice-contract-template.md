# Vertical Slice Contract: `[Slice-ID]` — `[Feature Name]`

> Copy and adapt this section into `.skills/_shared/blackboard/03-contracts.md` BEFORE launching parallel implementation pods.

## 1. Slice Scope & Assigned Pods
- **Business Capability:** [One-sentence end-to-end user outcome]
- **Target Projects & TFMs:** `[e.g., Erp.Contracts (net48;net8.0), Erp.Api (net8.0), Erp.WinForms (net48 VB.NET)]`
- **Wave 1 (Serial Foundation):** `data-persistence-agent` (+ `vbnet-csharp-modernizer` if `.vb`)
- **Wave 2 (Parallel Slices):** `backend-dotnet-agent`, `winforms-desktop-agent`, `web-frontend-agent`
- **Wave 3 (Adversarial Gate):** `qa-testing-agent` + `security-auditor-agent` (read-only)

---

## 2. Persistence & SQL Schema Contract
- **Schema & Table:** `[dbo.TableName]`
- **Columns & Precision:**
  - `Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY`
  - `[AmountColumn] DECIMAL(18,4) NOT NULL`
  - `RowVersion ROWVERSION NOT NULL`
- **Indexes & Constraints:** `IX_TableName_LookupKey (TenantId, Status) INCLUDE (CreatedAtUtc)`
- **Migration Safety:** Additive nullable/defaulted columns only; no automatic `Database.Migrate()` on web startup.

---

## 3. Shared DTO & Domain Interface Contract (`CLSCompliant`)
```csharp
// Exact namespace, property names, and nullability agreed across C# and VB.NET callers:
namespace App.Contracts.SliceName;

public sealed class ExampleCommandRequest
{
    public int EntityId { get; set; }
    public decimal Quantity { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
```

---

## 4. API / Service Endpoint Contract
- **Route & Verb:** `POST /api/v1/resources/{id:int}/action`
- **Authorization Policy:** `[Authorize(Policy = "...")]` + tenant ownership check
- **Responses:**
  - `200 OK` -> `ExampleSummaryDto`
  - `400 Bad Request` -> `ValidationProblemDetails`
  - `404 Not Found` -> `ProblemDetails`
  - `409 Conflict` -> `ProblemDetails` (optimistic concurrency mismatch)
- **Async Contract:** Propagate `CancellationToken` from HTTP action through EF Core / Dapper.

---

## 5. Desktop / Web Presentation Contract
- **WinForms `IView` / WPF ViewModel:** `[IExampleView properties, events, busy-state toggle; zero logic in InitializeComponent()]`
- **Razor / Blazor UI:** `[Route, @Html.AntiForgeryToken(), validation summary, empty/loading/error states]`

---

## 6. Acceptance & Adversarial Test Scenarios
1. **Happy Path:** Valid request persists state and returns expected DTO.
2. **Validation Boundary:** Negative/zero quantity or missing required fields returns `400` / `ErrorProvider` message.
3. **Concurrency Conflict:** Stale `RowVersion` returns `409` without overwriting newer row data.
4. **Security Check:** Unauthenticated/cross-tenant caller is rejected (`401`/`403`/`404`); 100% of SQL parameters are bound safely.
