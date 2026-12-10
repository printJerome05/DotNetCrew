# OWASP Top 10 .NET & ASP.NET Core Security Audit Checklist

## Table of Contents
1. [SQL Injection Across EF Core, Dapper & ADO.NET (A03)](#1-sql-injection-across-ef-core-dapper--adonet-a03)
2. [Broken Access Control, Attribute Traps & Multi-Tenant IDOR (A01)](#2-broken-access-control-attribute-traps--multi-tenant-idor-a01)
3. [Cross-Site Request Forgery (CSRF) & Cookie Hardening (A01/A05)](#3-cross-site-request-forgery-csrf--cookie-hardening-a01a05)
4. [Cross-Site Scripting (XSS) in Razor, Blazor & APIs (A03)](#4-cross-site-scripting-xss-in-razor-blazor--apis-a03)
5. [Path Traversal & File Upload Canonicalization (A01)](#5-path-traversal--file-upload-canonicalization-a01)
6. [Mass Assignment / Overposting & DTO Binding Rules (A04)](#6-mass-assignment--overposting--dto-binding-rules-a04)
7. [JWT, OIDC & Authentication Pitfalls (A07)](#7-jwt-oidc--authentication-pitfalls-a07)
8. [Insecure Deserialization & Polymorphic JSON Gadgets (A08)](#8-insecure-deserialization--polymorphic-json-gadgets-a08)
9. [Server-Side Request Forgery (SSRF) & Outbound HttpClient (A10)](#9-server-side-request-forgery-ssrf--outbound-httpclient-a10)
10. [Cryptographic Failures, Secrets & NuGet Supply Chain (A02/A06)](#10-cryptographic-failures-secrets--nuget-supply-chain-a02a06)

---

## 1. SQL Injection Across EF Core, Dapper & ADO.NET (A03)

LINQ expressions (`Where(x => x.Email == email)`) parameterize values automatically, which lulls developers into unsafe habits the moment they drop down to raw SQL for performance or reporting.

### EF Core Raw SQL Traps
- **CRITICAL (`FromSqlRaw` / `ExecuteSqlRaw` with C# `$""` or VB `$""` / `&`):**
  ```csharp
  // VULNERABLE: C# interpolates string BEFORE passing to FromSqlRaw!
  var orders = await db.Orders
      .FromSqlRaw($"SELECT * FROM Orders WHERE CustomerCode = '{code}'")
      .ToListAsync(ct);
  ```
  ```csharp
  // SECURE: FromSql (EF Core 7+) or FromSqlInterpolated accepts FormattableString and creates DbParameters
  var orders = await db.Orders
      .FromSql($"SELECT * FROM Orders WHERE CustomerCode = {code}")
      .AsNoTracking()
      .ToListAsync(ct);
  ```
- **Dynamic Column / `ORDER BY` Injection:** SQL parameters cannot bind identifiers (table or column names). Whenever an endpoint accepts `sortBy` or `sortDir`, verify a strict exhaustive `switch` mapping to constant column identifiers—never interpolate `sortBy` even after basic regex stripping.

### Dapper & ADO.NET Traps
- **Dapper:** Flag any `connection.QueryAsync($"... {userInput} ...")` or string concatenation. Require `@ParamName` placeholders paired with anonymous objects or `DynamicParameters`. When building optional `WHERE` clauses with `SqlBuilder`, verify every dynamic filter still binds values via `@param`.
- **ADO.NET (C# & VB.NET):** Flag `SqlCommand`, `OleDbCommand`, `NpgsqlCommand`, or `SqliteCommand` where `CommandText` concatenates variables. Also flag stored procedures (`CommandType.StoredProcedure`) that internally execute `EXEC(@DynamicSql)` without `sp_executesql` parameterization!
  ```csharp
  // SECURE ADO.NET: Explicit SqlDbType + Length avoids query plan cache bloat and blocks SQLi
  cmd.CommandText = "SELECT InvoiceId, Total FROM dbo.Invoices WHERE AccountNo = @AccountNo;";
  cmd.Parameters.Add("@AccountNo", SqlDbType.NVarChar, 32).Value = accountNo;
  ```

---

## 2. Broken Access Control, Attribute Traps & Multi-Tenant IDOR (A01)

Broken access control is consistently the #1 real-world vulnerability in business `.NET` applications because compiler checks pass even when authorization checks are completely absent.

### `[Authorize]` vs `[AllowAnonymous]` Inheritance Traps
- **Controller-Level `[AllowAnonymous]`:** In ASP.NET Core MVC/Web API, `[AllowAnonymous]` short-circuits **all** authorization filters in the pipeline. Putting `[AllowAnonymous]` on a controller class makes `[Authorize(Roles = "Admin")]` on an action inside that controller **completely inert**!
- **Missing Default Deny:** Unless `AuthorizationOptions.FallbackPolicy` is configured to require authenticated users globally, any new controller or Minimal API `app.MapPost(...)` missing `[Authorize]` or `.RequireAuthorization()` is publicly callable without a token.
- **Role vs Policy Drift:** Check string typos in `[Authorize(Roles = "Administrator")]` vs `"Admin"`, and verify sensitive actions validate claims/permissions on the server rather than relying on hidden Blazor/Razor UI buttons.

### Insecure Direct Object Reference (IDOR) & Multi-Tenant Leaks
- **Primary-Key Lookup Without Ownership Predicate:**
  ```csharp
  // VULNERABLE IDOR: Authenticated Tenant A user requests GET /api/invoices/10492 (owned by Tenant B)
  var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
  ```
  ```csharp
  // SECURE: Scope query explicitly by server-resolved TenantId / UserId from HttpContext.User claims
  var tenantId = currentUser.GetRequiredTenantId();
  var invoice = await db.Invoices
      .AsNoTracking()
      .FirstOrDefaultAsync(i => i.Id == id && i.TenantId == tenantId, ct);
  ```
- **EF Core Global Query Filter Bypasses:**
  1. Never trust `TenantId` passed from route, query string, or JSON request body—resolve it exclusively from verified server-side auth claims.
  2. Audit every `.IgnoreQueryFilters()` call (frequently added for admin jobs and accidentally reused by user-facing services).
  3. Watch out for `DbContext` lifetime mismatches: if `TenantId` is captured once in a singleton/pooled service instead of resolved per-request via a scoped `ITenantProvider` referenced inside the `DbContext` expression tree, tenants will bleed across requests!
  4. Remember raw Dapper and `FromSqlRaw` queries **do not** automatically apply EF Core `HasQueryFilter` predicates!

---

## 3. Cross-Site Request Forgery (CSRF) & Cookie Hardening (A01/A05)

- **Mutating MVC / Razor Endpoints:** Every cookie-authenticated `POST`, `PUT`, `PATCH`, or `DELETE` controller action (including JSON AJAX endpoints called by a cookie-authenticated SPA!) must enforce antiforgery validation via `[AutoValidateAntiforgeryToken]` globally on MVC controllers or explicit `[ValidateAntiForgeryToken]` / `IAntiforgery.ValidateRequestAsync(httpContext)`.
- **Minimal APIs (.NET 8+):** Minimal APIs added `app.UseAntiforgery()` middleware; verify mutating form/cookie endpoints do not call `.DisableAntiforgery()` unless authenticated strictly via `Authorization: Bearer` headers (not cookies).
- **Cookie Flags:** Authentication and session cookies must enforce `HttpOnly = true`, `SecurePolicy = CookieSecurePolicy.Always`, and `SameSite = SameSiteMode.Lax` (or `Strict`). Flag `SameSiteMode.None` unless strictly required for cross-site OIDC/federated flows and paired with rigorous CSRF tokens.

---

## 4. Cross-Site Scripting (XSS) in Razor, Blazor & APIs (A03)

Razor (`@model.Name`) and Blazor (`@userText`) HTML-encode text by default, so XSS in `.NET` concentrates in explicit raw-rendering escapes and non-HTML contexts:

- **Direct Raw Sinks:** Flag `@Html.Raw(untrusted)`, `new HtmlString(untrusted)`, and Blazor `(MarkupString)untrusted`. If rich HTML is required (e.g., CMS or markdown notes), verify server-side sanitization with an allowlist HTML sanitizer (`HtmlSanitizer`) *before* rendering—never regex tag-stripping.
- **URI Scheme XSS (`javascript:` / `data:`):**
  ```html
  <!-- VULNERABLE: Razor HTML-encodes attributes, NOT the javascript: protocol! -->
  <a href="@Model.WebsiteUrl">Visit Profile</a>
  ```
  Verify user-supplied URLs are parsed with `Uri.TryCreate(input, UriKind.Absolute, out var uri)` and restricted strictly to `uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp`.
- **Inline `<script>` Context:** Putting `@Model.UserInput` inside a `<script>const name = '@Model.UserInput';</script>` block allows quote/backslash breakout even with HTML encoding; serialize via `JsonSerializer.Serialize` or `JavaScriptEncoder.Default` instead, or pass data via `data-*` HTML attributes.

---

## 5. Path Traversal & File Upload Canonicalization (A01)

- **The `.NET` `Path.Combine` Trap:** Many developers assume `Path.Combine(uploadsRoot, fileName)` stays inside `uploadsRoot`. In `.NET`, if `fileName` is rooted (e.g., `/etc/passwd`, `\Windows\win.ini`, or `C:\inetpub\wwwroot\web.config`), **`Path.Combine` completely ignores `uploadsRoot` and returns `fileName`!** Even relative `..\..\web.config` traverses upward.
- **Required Canonicalization Pattern:**
  ```csharp
  // SECURE: Normalize base with trailing separator + Path.GetFullPath + OrdinalIgnoreCase prefix check
  string baseDir = Path.GetFullPath(uploadsRoot);
  if (!baseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
      baseDir += Path.DirectorySeparatorChar;

  string safeFileName = Path.GetFileName(userFileName); // strips directory segments when subdirs aren't needed
  string candidatePath = Path.GetFullPath(Path.Combine(baseDir, safeFileName));

  if (!candidatePath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
      throw new SecurityException("Path traversal detected.");
  ```
- **File Upload Execution Risks:** Never save uploaded files inside `wwwroot` under user-chosen filenames or executable extensions (`.aspx`, `.ashx`, `.config`, `.cshtml`, `.html`, `.svg` with inline script). Store uploads outside the web root with generated `Guid` filenames, validate magic file header bytes (not just `IFormFile.ContentType`), and enforce `RequestSizeLimit`.

---

## 6. Mass Assignment / Overposting & DTO Binding Rules (A04)

- **Never Bind EF Core Entities Directly:** If `UpdateUser([FromBody] AppUser user)` or `TryUpdateModelAsync(entity)` binds directly to a persistence model, an attacker can inject `"isAdmin": true`, `"tenantId": "..."`, or `"creditLimit": 999999` into the JSON/form payload.
- **Nullable Value-Type `[Required]` Trap (Pre-`required` C#):** On non-nullable value types (`int Amount`, `Guid TenantId`), `[Required]` in DataAnnotations always succeeds with `0` or `Guid.Empty` because the struct is never `null`! Require `int?` + `[Required]` (or C# 11 `required` / `FluentValidation` rules) on critical numeric/GUID inputs.
- **Remediation:** Always bind to narrow, purpose-built request records/DTOs containing *only* user-editable fields.

---

## 7. JWT, OIDC & Authentication Pitfalls (A07)

Audit `AddJwtBearer` and custom token handlers closely:
- **`TokenValidationParameters` Weaknesses:**
  - `ValidateIssuer = false` or `ValidateAudience = false` allows tokens minted for a completely different tenant/service to authenticate.
  - `ValidateLifetime = false` or default 5-minute `ClockSkew` (tighten `ClockSkew` to `TimeSpan.FromSeconds(30)` - `TimeSpan.FromMinutes(1)` for short-lived tokens).
  - `RequireSignedTokens = false` or custom `SignatureValidator` delegates that skip cryptographic verification (the `.NET` equivalent of `alg: none`).
  - Weak symmetric HMAC keys (`Encoding.UTF8.GetBytes("secret")`) hardcoded in `appsettings.json`. Require >= 256-bit high-entropy keys stored in user-secrets / Key Vault / environment variables.
- **Password Hashing:** Flag `MD5`, `SHA1`, `SHA256` without KDF, or static salts for user passwords. Require `PasswordHasher<TUser>` (PBKDF2 with high iterations), Argon2id, or bcrypt, and constant-time comparison (`CryptographicOperations.FixedTimeEquals`) for webhook HMACs and API keys.

---

## 8. Insecure Deserialization & Polymorphic JSON Gadgets (A08)

- **Banned RCE Formatters (Critical):**
  - `BinaryFormatter` (obsolete/removed in modern .NET, still prevalent in `.NET Framework` caching, remoting, ViewState, and clipboard/file storage)
  - `SoapFormatter`, `NetDataContractSerializer`, `LosFormatter`, `ObjectStateFormatter`
  - `JavaScriptSerializer` configured with `SimpleTypeResolver`
  - `XmlSerializer` constructed with a **user-controlled `Type`** argument
- **Newtonsoft.Json `TypeNameHandling`:** Setting `TypeNameHandling.All`, `Auto`, `Objects`, or `Arrays` lets an attacker pass `"$type": "System.Windows.Data.ObjectDataProvider..."` to achieve instant Remote Code Execution unless locked down by an explicit allowlist `ISerializationBinder`. Prefer `System.Text.Json` (which rejects arbitrary `$type` instantiation unless explicit `[JsonDerivedType]` attributes declare a closed hierarchy).

---

## 9. Server-Side Request Forgery (SSRF) & Outbound HttpClient (A10)

Whenever an API fetches webhooks, PDF/image previews, avatars, or OIDC discovery URLs from user input:
1. Validate scheme strictly (`https` only in production).
2. Resolve DNS and block loopback (`127.0.0.0/8`, `::1`), RFC 1918 private networks (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`), link-local / cloud metadata (`169.254.169.254`), and internal `.local`/corp hostnames.
3. Disable automatic HTTP redirects (`SocketsHttpHandler.AllowAutoRedirect = false`) so an external `302 Found -> http://169.254.169.254/latest/meta-data/` cannot bypass the initial URL check!
4. Never disable TLS certificate validation (`ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator`).

---

## 10. Cryptographic Failures, Secrets & NuGet Supply Chain (A02/A06)

- **Hardcoded Secrets:** Audit `appsettings.json`, `appsettings.Development.json`, `Web.config`, `launchSettings.json`, and C#/VB constants for connection strings with `Password=`/`Pwd=`, JWT signing keys, Azure Storage account keys, AWS keys, SMTP passwords, and Stripe/SendGrid tokens. Verify `.gitignore` excludes local secret files and check `git log` assumptions if secrets already landed in tracked files (rotation required, not just deletion!).
- **Weak Randomness & Crypto:** Flag `System.Random` used for OTP codes, password reset tokens, nonces, or session IDs (`System.Random` is predictable; require `RandomNumberGenerator.GetBytes` or `RandomNumberGenerator.GetInt32`). Flag `DES`, `TripleDES`, `RC2`, `AES-ECB` (`CipherMode.ECB`), and hardcoded IVs.
- **Vulnerable Dependencies:** Check `dotnet list package --vulnerable --include-transitive` (and legacy `packages.config` versions for old `Newtonsoft.Json`, `System.Drawing.Common`, `Microsoft.Data.SqlClient`, or `SharpZipLib` CVEs).
