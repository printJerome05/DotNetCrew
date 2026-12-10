# Legacy Desktop, WinForms, WPF & VB.NET Security Audit Guide

## Table of Contents
1. [Why Thick-Client Desktop Threat Models Differ from Web Servers](#1-why-thick-client-desktop-threat-models-differ-from-web-servers)
2. [Plaintext Secrets in Distributed `App.config`, `Settings.settings` & IL](#2-plaintext-secrets-in-distributed-appconfig-settingssettings--il)
3. [DPAPI (`ProtectedData`) & Config Encryption Boundaries](#3-dpapi-protecteddata--config-encryption-boundaries)
4. [Direct Client-to-SQL Server Architecture Risks & Mitigations](#4-direct-client-to-sql-server-architecture-risks--mitigations)
5. [VB.NET SQL Injection, Late-Binding & Shell Execution Hazards](#5-vbnet-sql-injection-late-binding--shell-execution-hazards)
6. [Insecure Temp Files, Local Storage & PII Residue](#6-insecure-temp-files-local-storage--pii-residue)
7. [ClickOnce, Auto-Updaters, DLL Hijacking & Authenticode Signing](#7-clickonce-auto-updaters-dll-hijacking--authenticode-signing)

---

## 1. Why Thick-Client Desktop Threat Models Differ from Web Servers

The single biggest security mistake in enterprise C# and VB.NET WinForms/WPF applications is **treating the desktop client as a trusted server**.

Every `.exe`, `.dll`, and `.exe.config` deployed via ClickOnce, MSI, MSIX, ZIP, or a LAN `\\fileserver\Apps\` share sits directly on an end user's workstation:
- Any user (or malware running under that user's Windows account) can open `App.exe.config` in Notepad.
- Any user can drag a `.NET` assembly into **ILSpy** or **dnSpy** and read every `Private Const ApiKey As String = "..."` or obfuscated byte array in seconds—IL obfuscators delay reverse engineering by minutes, never stop it.
- Any client-side `btnDeleteInvoice.Visible = (CurrentUser.Role = "Admin")` check in a WinForms form can be toggled in memory or bypassed entirely if the underlying SQL Server login or API token already has `DELETE` permissions.

**Golden Rule for Desktop Audits:** Anything shipped inside a WinForms/WPF installation folder or held in client memory belongs to the local Windows user. Authorization and secret custody must be enforced at the database or middle-tier API boundary.

---

## 2. Plaintext Secrets in Distributed `App.config`, `Settings.settings` & IL

### High-Risk Locations to Inspect in Every Desktop Repo
1. **`App.config` (`<connectionStrings>` and `<appSettings>`):**
   ```xml
   <!-- CRITICAL WHEN DISTRIBUTED TO WORKSTATIONS: Shared SQL 'sa' or db_owner login! -->
   <connectionStrings>
     <add name="ErpDb" connectionString="Server=sql01.corp.local;Database=ErpProd;User Id=sa;Password=ProdP@ssw0rd!;Encrypt=False" />
   </connectionStrings>
   ```
2. **Visual Studio `Properties\Settings.settings` / VB.NET `My Project\Settings.settings`:**
   - Designers often generate default connection strings right inside `Settings.Designer.cs` / `Settings.Designer.vb` (`[DefaultSettingValueAttribute("Data Source=...;Password=...")]`), embedding the production password directly into compiled assembly metadata even when `App.config` is cleaned!
3. **Hardcoded Constants & Shared Modules:**
   - VB.NET `Module modGlobals` or C# `static class AppConstants` containing SMTP credentials, Azure Blob SAS keys with full account write permissions, FTP passwords, or third-party REST master API keys.

### Audit Verdict Guidelines
- **Shared high-privilege DB credentials (`sa`, `db_owner`, or broad `INSERT/UPDATE/DELETE`) inside a distributed client:** Flag as **Critical**. Anyone with access to the `.exe.config` can connect via SSMS/`sqlcmd` and read, alter, or drop the entire production database.
- **Master third-party API / cloud storage keys embedded in client binaries:** Flag as **Critical** or **High**; move third-party calls behind an authenticated backend API or issue short-lived, scoped SAS/delegation tokens per user.

---

## 3. DPAPI (`ProtectedData`) & Config Encryption Boundaries

When a desktop application legitimately caches **per-user** tokens (such as an OAuth refresh token or a user's personal API credential entered at login), never persist it in plaintext XML/JSON in `%APPDATA%` or `My.Settings`.

### Using Windows DPAPI Correctly (`System.Security.Cryptography.ProtectedData`)
- **Prefer `DataProtectionScope.CurrentUser` over `LocalMachine`:**
  - `CurrentUser` ties decryption to the logged-in Windows user's DPAPI master key, preventing other accounts on a shared terminal server / kiosk PC from decrypting the token.
  - `LocalMachine` allows **any** process or low-privileged user running on that same Windows machine to call `ProtectedData.Unprotect` (unless an additional secret entropy source outside the machine is supplied, which a standalone thick client rarely has).
- **Important Caveat on `ConfigurationManager` DPAPI (`ProtectSection`):**
  - Encrypting `<connectionStrings>` via `DataProtectionConfigurationProvider` or `RsaProtectedConfigurationProvider` protects secrets at rest from *other* users or stolen disk backups, **not** from the logged-in user whose app itself decrypts the config at runtime! Never accept DPAPI encryption of `App.config` as a substitute for removing `sa` credentials from a client app.

```vbnet
' SECURE VB.NET (Option Strict On): Per-user token caching via Windows DPAPI CurrentUser scope
Imports System.Security.Cryptography
Imports System.Text

Public NotInheritable Class UserTokenStore
    Private Shared ReadOnly PurposeEntropy As Byte() = Encoding.UTF8.GetBytes("Contoso.ErpClient.RefreshToken.v1")

    Public Shared Function ProtectToken(plainToken As String) As String
        Dim rawBytes As Byte() = Encoding.UTF8.GetBytes(plainToken)
        Dim cipherBytes As Byte() = ProtectedData.Protect(rawBytes, PurposeEntropy, DataProtectionScope.CurrentUser)
        Return Convert.ToBase64String(cipherBytes)
    End Function

    Public Shared Function UnprotectToken(base64Cipher As String) As String
        Dim cipherBytes As Byte() = Convert.FromBase64String(base64Cipher)
        Dim plainBytes As Byte() = ProtectedData.Unprotect(cipherBytes, PurposeEntropy, DataProtectionScope.CurrentUser)
        Return Encoding.UTF8.GetString(plainBytes)
    End Function
End Class
```

---

## 4. Direct Client-to-SQL Server Architecture Risks & Mitigations

Legacy WinForms applications routinely connect directly from client PCs to SQL Server over TCP 1433. Audit these deployments across three tiers of risk:

1. **Direct Client-to-SQL over Public Internet / Unsegmented WAN:**
   - **Critical Risk:** Exposing TCP 1433 across untrusted networks invites credential stuffing, TLS downgrade (`Encrypt=False` / `TrustServerCertificate=True`), and full database extraction from a single compromised laptop.
   - **Remediation:** Encapsulate data access behind an HTTPS ASP.NET Core Web API middle tier with JWT/Windows/OIDC authentication.
2. **Intranet Direct Client-to-SQL (When Legacy Constraints Prevent Immediate API Migration):**
   - Require **Windows Integrated Authentication** (`Integrated Security=True;` / `Trusted_Connection=True;`) mapped to Active Directory security groups instead of shared SQL passwords.
   - Enforce **TLS encryption without blind certificate trust**: `Encrypt=True;TrustServerCertificate=False;` with a valid CA-issued certificate on SQL Server.
   - Apply **strict database-level RBAC**: revoke direct `SELECT/INSERT/UPDATE/DELETE` on raw tables where possible and grant `EXECUTE` only on parameterized stored procedures or row-level-security (`CREATE SECURITY POLICY`) views that inspect `ORIGINAL_LOGIN()` / `SUSER_SNAME()`.

---

## 5. VB.NET SQL Injection, Late-Binding & Shell Execution Hazards

### VB.NET String Concatenation SQL Injection
Legacy VB.NET forms frequently build SQL directly inside button click handlers using `&`, `+`, `String.Format`, or `$""`:

```vbnet
' VULNERABLE VB.NET: Classic WinForms TextBox SQL Injection (e.g., entering: 0 OR 1=1 --)
Dim sql As String = "SELECT * FROM Customers WHERE CustomerId = " & txtCustomerId.Text &
                    " AND LastName LIKE '%" & txtSearch.Text & "%'"
Using cmd As New SqlCommand(sql, conn)
    adapter.SelectCommand = cmd
    adapter.Fill(dt)
End Using
```

```vbnet
' SECURE VB.NET: Option Strict On + Explicit SqlDbType Parameterization
Const sql As String = "SELECT CustomerId, LastName, CreditLimit FROM dbo.Customers " &
                      "WHERE CustomerId = @CustomerId AND LastName LIKE @SearchPattern;"
Using cmd As New SqlCommand(sql, conn)
    Dim parsedId As Integer
    If Not Integer.TryParse(txtCustomerId.Text, parsedId) Then
        Throw New ArgumentException("Invalid Customer ID.")
    End If
    cmd.Parameters.Add("@CustomerId", SqlDbType.Int).Value = parsedId
    cmd.Parameters.Add("@SearchPattern", SqlDbType.NVarChar, 120).Value = "%" & txtSearch.Text.Trim() & "%"
    Using adapter As New SqlDataAdapter(cmd)
        adapter.Fill(dt)
    End Using
End Using
```

- **Important `DataTable.Select` / `DataView.RowFilter` Note:** Even in-memory `dt.Select("Code = '" & txtCode.Text & "'")` suffers from expression injection (causing crashes, filter bypasses, or DoS via wildcard abuse); escape single quotes (`val.Replace("'", "''")`) and `[` / `%` / `*` metacharacters, or filter with strongly-typed LINQ-to-DataSet (`dt.AsEnumerable().Where(...)`).

### `Option Strict Off`, `CallByName` & `Interaction.Shell`
- **`Microsoft.VisualBasic.Interaction.CallByName(target, methodFromInput, CallType.Method, ...)`:** Allows arbitrary method invocation on target objects if the member name comes from external config/messages.
- **`Interaction.Shell(...)` and `Process.Start("cmd.exe", "/c " & userFilePath)`:** Classic command injection! Furthermore, in `.NET Framework`, `ProcessStartInfo.UseShellExecute` defaults to **`true`** (whereas in `.NET Core`/`.NET 8+` it defaults to `false`). Passing a user-controlled URL or document path to `Process.Start` with `UseShellExecute = true` can execute `.bat`, `.cmd`, `.hta`, `.lnk`, or UNC SMB credential-harvesting paths (`\\attacker.com\share\file`)! Always validate scheme/extension and set `UseShellExecute = false` with explicit `ArgumentList` (or properly quoted arguments against a fixed executable path).

---

## 6. Insecure Temp Files, Local Storage & PII Residue

Desktop apps constantly export PDFs, Crystal/RDLC reports, CSVs, and Excel workbooks to disk before previewing or emailing them:
- **World-Writable Root Folders (`C:\Temp\export.csv`):** On multi-user Windows machines or Citrix/RDS servers, `C:\Temp` or `C:\AppExports` exposes payroll/medical/financial exports to every user on the server! Always write user-scoped temporary files under `Path.GetTempPath()` (which resolves to the per-user `%LOCALAPPDATA%\Temp\`) or `Environment.SpecialFolder.LocalApplicationData`.
- **Predictable Filenames & Leftover PII:** Avoid fixed names like `Path.Combine(Path.GetTempPath(), "report.pdf")`. Create a dedicated per-session subdirectory with a `Guid` name, open sensitive scratch streams with `FileShare.None` (and `FileOptions.DeleteOnClose` when external viewers aren't needed), and scrub leftover exports on form/app exit.
- **Clipboard & Crash Logs:** Flag diagnostic loggers or unhandled exception dialogs that dump full `ConnectionString` values, plaintext passwords, SSNs, or bearer tokens into world-readable `.log` files or crash emails.

---

## 7. ClickOnce, Auto-Updaters, DLL Hijacking & Authenticode Signing

- **Unauthenticated / Plain-HTTP Update Channels:** If a WinForms/WPF app checks `http://updates.company.com/version.xml` (or an SMB file share writable by `"Everyone"` / `"Domain Users"`) and executes the downloaded `setup.exe` or `.msi`, any network MITM or compromised LAN machine achieves instant domain-wide RCE!
  - **Audit Requirement:** Update endpoints must use **HTTPS** (or strictly read-only ACLs on SMB shares where only the release service account has `Modify`/`Write` permissions), verify **SHA-256 hashes**, and validate **Authenticode signatures** before executing installers.
- **Authenticode Code Signing:** Production `.exe`, `.dll`, `.msi`, `.msix`, and ClickOnce `.application`/`.manifest` files must be signed with a valid organization code-signing certificate using SHA-256 (`signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 ...`), never self-signed test `.pfx` files committed into source control! Flag any `.pfx` / `.snk` private key + password committed to the repo.
- **Plugin `Assembly.LoadFrom` from Writable Folders:** Loading add-in DLLs via `Assembly.LoadFrom` from `%APPDATA%` or a user-writable network folder without signature verification enables trivial persistence and privilege escalation.

---

## 8. Quick Desktop & Legacy VB.NET Audit Matrix

| Threat Vector | Typical Legacy Smell | Severity | Recommended Target State |
| :--- | :--- | :--- | :--- |
| Distributed DB Credentials | `User Id=sa;Password=...` in `App.config` or `Settings.Designer.vb` | **Critical** | HTTPS middle-tier API, or AD `Integrated Security=True` + least-privilege DB roles |
| Unencrypted SQL Transport | `Encrypt=False` or `TrustServerCertificate=True` over WAN/LAN | **High** | `Encrypt=True;TrustServerCertificate=False` with CA-signed SQL Server cert |
| VB String-Concat SQLi | `"WHERE Id = " & txtId.Text` in `SqlCommand` / `SqlDataAdapter` | **Critical** | Parameterized `@Id` with explicit `SqlDbType` and length |
| Late-Bound Shell / Reflection | `Interaction.Shell(...)`, `CallByName`, or `UseShellExecute = True` on untrusted paths | **High** | `ProcessStartInfo` with `UseShellExecute = False`, fixed binary path, validated args |
| Multi-User Temp File Leaks | Writing reports/CSVs to `C:\Temp\export.csv` | **Medium/High** | Per-user `Path.GetTempPath()` + `Guid` subfolder + `FileShare.None` cleanup |
| Unsigned / Plain-HTTP Updates | ClickOnce or custom updater pulling `http://...` or Everyone-writable SMB share | **Critical** | HTTPS or read-only ACL SMB share + SHA-256 + Authenticode signature check |

