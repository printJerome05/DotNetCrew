# .NET Application Security Audit Report

- **Target Scope:** `<Solution / Project / PR Diff>`
- **Target Frameworks & Stack:** `<e.g., net8.0 ASP.NET Core Web API + EF Core / net48 VB.NET WinForms + ADO.NET>`
- **Auditor Pod:** `security-auditor-agent` (Strict Read-Only Mode — Zero Application Files Modified)
- **Audit Date (UTC):** `<YYYY-MM-DD>`
- **Release Gate Verdict:** `<BLOCKED | PASS WITH ADVISORIES | PASS>`

---

## 1. Executive Summary & Severity Totals

| Severity | Count | Release Gate Impact |
| :--- | :---: | :--- |
| **Critical** | 0 | **Blocker** — Must fix and re-audit before merge/deploy |
| **High** | 0 | **Blocker** — Must fix and re-audit before merge/deploy |
| **Medium** | 0 | Advisory — Remediate in current sprint or document compensating control |
| **Low / Info** | 0 | Hardening — Defense-in-depth improvement |

**Key Trust Boundaries Audited:**
- Authentication & Authorization (`[Authorize]`, `[AllowAnonymous]`, JWT/Cookies, RBAC/Claims)
- Multi-Tenant & Object Ownership Isolation (IDOR, EF Core Query Filters, Dapper/ADO.NET predicates)
- Data Access & Injection Sinks (`FromSqlRaw`, Dapper, `SqlCommand`, dynamic `ORDER BY`)
- Web / Desktop Attack Surface (XSS, CSRF, Path Traversal, SSRF, Deserialization, Secrets, Thick-Client Configs)

---

## 2. Detailed Findings

### `[CRITICAL-01]` `<Short Vulnerability Title>`
- **Category:** `<OWASP Category, e.g., A03:2021 Injection / A01:2021 Broken Access Control>`
- **Location:** `<path/to/File.cs or File.vb>` (Lines `<start>-<end>`)
- **Confidence:** `<Confirmed | High | Needs Runtime Verification>`
- **Route Remediation To:** `<backend-dotnet-agent | data-persistence-agent | web-frontend-agent | winforms-desktop-agent | vbnet-csharp-modernizer | devops-release-agent>`

**Vulnerable Code Observed:**
```csharp
// Excerpt from audited file (read-only snapshot)
```

**Exploit Scenario (Proof of Risk):**
> `<2-3 concrete sentences explaining how an attacker or unauthorized user reaches this code path and what impact results.>`

**Proposed Secure Patch (For Owning Implementation Pod):**
```csharp
// Exact drop-in secure replacement code
```

---

## 3. Verified Controls & False-Positive Dispositions

- **Verified Secure Controls:**
  - `<e.g., Confirmed all 14 Dapper queries in OrderReadRepository bind @TenantId from ClaimsPrincipal.>`
- **Scanner Leads Triaged as Safe / Compensated:**
  - `<e.g., SEC006 [AllowAnonymous] on HealthController.Live() returns static 200 OK with zero sensitive data.>`

---

## 4. Recommended Verification Tests for `qa-testing-agent`

1. `<e.g., Add WebApplicationFactory negative test asserting Tenant A JWT receives 404 NotFound when requesting Tenant B invoice ID.>`
2. `<e.g., Add regression test confirming malicious '../web.config' filename throws SecurityException in AttachmentStorageService.>`
