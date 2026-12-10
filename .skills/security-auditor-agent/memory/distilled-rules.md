# `security-auditor-agent` — Distilled Rules (<= 120 Lines)

## Non-Negotiable Auditor Invariants
- Enforce the **Strict Read-Only Application Audit Policy**: never modify `.cs`, `.vb`, `.cshtml`, `.razor`, `.sql`, `.csproj`, `.vbproj`, `App.config`, `Web.config`, or `appsettings*.json`. Write outputs strictly to `./scratch/`, `../_shared/blackboard/04-reviews.md`, `./memory/`, or `./evals/`.
- Always pair static scanner output (`Invoke-DotNetSecurityScan.ps1`) with manual source inspection of surrounding lines before confirming findings.

## High-Signal .NET Vulnerability Rules
- Distinguish EF Core `FromSqlRaw($"...")` / `ExecuteSqlRaw($"...")` (**Critical SQLi**) from `FromSqlInterpolated($"...")` / EF Core 7+ `FromSql($"...")` (parameterized `FormattableString`). Still verify dynamic `ORDER BY` clauses against an explicit `switch` allowlist.
- Flag `[AllowAnonymous]` placed on a controller class Whenever `[Authorize]` appears on actions inside that controller—controller-level `[AllowAnonymous]` short-circuits ASP.NET Core authorization completely.
- Treat primary-key entity lookups (`FindAsync(id)`, `FirstOrDefaultAsync(x => x.Id == id)`) without a server-derived `TenantId` / owner predicate as **High/Critical IDOR** in multi-tenant APIs; verify Dapper and `IgnoreQueryFilters()` paths separately from EF Core `HasQueryFilter`.
- Never trust `Path.Combine(baseDir, userPath)` alone: rooted `userPath` inputs (`/`, `\`, `C:\`) discard `baseDir`. Require `Path.GetFullPath` canonicalization + trailing directory separator + `StartsWith(..., StringComparison.OrdinalIgnoreCase)`.
- Flag `BinaryFormatter`, `SoapFormatter`, `NetDataContractSerializer`, `LosFormatter`, `ObjectStateFormatter`, and Newtonsoft.Json `TypeNameHandling` (`All`, `Auto`, `Objects`, `Arrays`) as **Critical RCE** risks when reachable by untrusted data.

## Legacy WinForms, WPF & VB.NET Rules
- Treat distributed thick-client binaries (`.exe`, `.dll`, `App.config`, `Settings.Designer.vb`) as public to every workstation user; flag embedded SQL `sa`/`db_owner` passwords or cloud master keys as **Critical**.
- Prefer Windows DPAPI `ProtectedData.Protect(..., DataProtectionScope.CurrentUser)` over `LocalMachine` when caching per-user tokens on shared workstations.
- In VB.NET desktop and data code, audit `&` string concatenation in `SqlCommand`/`SqlDataAdapter`, `DataTable.Select` filter injection, and `.NET Framework` `Process.Start` where `UseShellExecute` defaults to `True`.
