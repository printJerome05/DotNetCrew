# Windows Desktop Publishing & Installers: WinForms, WPF, ClickOnce, MSIX, Velopack & WiX

## Table of Contents
1. [Publishing Modes: Framework-Dependent vs Self-Contained vs Single-File](#1-publishing-modes-framework-dependent-vs-self-contained-vs-single-file)
2. [Why `<PublishTrimmed>true</PublishTrimmed>` Breaks WinForms & WPF](#2-why-publishtrimmedtruepublishtrimmed-breaks-winforms--wpf)
3. [Architecture Bitness (`x86` vs `x64` vs `AnyCPU`) & Native/COM Bundling](#3-architecture-bitness-x86-vs-x64-vs-anycpu--nativecom-bundling)
4. [Choosing the Right Windows Desktop Installer Technology](#4-choosing-the-right-windows-desktop-installer-technology)
5. [ClickOnce Publishing & Authenticode Signing Playbook](#5-clickonce-publishing--authenticode-signing-playbook)
6. [Velopack, MSIX Virtualization Traps & WiX Enterprise MSI](#6-velopack-msix-virtualization-traps--wix-enterprise-msi)
7. [Production Desktop Crash Telemetry & Local Mini-Dumps](#7-production-desktop-crash-telemetry--local-mini-dumps)

---

## 1. Publishing Modes: Framework-Dependent vs Self-Contained vs Single-File

When publishing modern `.NET` (`net8.0-windows` / `net9.0-windows`) C# or VB.NET WinForms and WPF apps, pick the deployment topology explicitly inside a checked-in `Properties\PublishProfiles\FolderProfile.pubxml`:

| Deployment Mode | MSBuild Properties | Best For | Key Trade-off |
| :--- | :--- | :--- | :--- |
| **Framework-Dependent (`FDD`)** | `<SelfContained>false</SelfContained>` | Managed corporate fleets where IT pushes `.NET Desktop Runtime` via Intune/WSUS | Tiny 2-15 MB package, automatic OS-level `.NET` security patching; prompts user if Desktop Runtime is missing |
| **Self-Contained (`SCD`)** | `<SelfContained>true</SelfContained>` + `<RuntimeIdentifier>win-x64</RuntimeIdentifier>` | External customers, unmanaged store PCs, kiosks without preinstalled `.NET` | Zero runtime prerequisites (140-180 MB); **you** own re-publishing whenever `.NET` ships runtime security patches |
| **Single-File + ReadyToRun** | SCD + `<PublishSingleFile>true</PublishSingleFile>` + `<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>` + `<PublishReadyToRun>true</PublishReadyToRun>` | Portable field utilities & fast cold-start desktop apps | Bundles managed + native WPF/WinForms DLLs into one `.exe` with AOT-precompiled ReadyToRun native code |

> **WPF Native DLL Trap with `PublishSingleFile`:** WPF depends on unmanaged native DLLs (`wpfgfx_cor3.dll`, `PresentationNative_cor3.dll`, `D3DCompiler_47_cor3.dll`). If you set `<PublishSingleFile>true</PublishSingleFile>` without `<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>`, users get five loose native `.dll` files beside the `.exe`—if they copy only the `.exe` to their Desktop, the app crashes silently on launch!

---

## 2. Why `<PublishTrimmed>true</PublishTrimmed>` Breaks WinForms & WPF

Developers tempted to shrink a 160 MB self-contained `.exe` frequently add `<PublishTrimmed>true</PublishTrimmed>` (and sometimes suppress `NETSDK1175` via `<_SuppressWinFormsTrimError>true</_SuppressWinFormsTrimError>`). **Treat this as a Critical Release Blocker (`REL001`)!**

### Exact Runtime Failure Mechanisms
ILLink static trimming removes types, constructors, and property getters/setters that have no direct static call site in IL. Both WinForms and WPF rely pervasively on **unannotated runtime reflection**:
1. **WinForms DataBinding (`BindingSource` & `Control.DataBindings`):** `txtName.DataBindings.Add("Text", viewModel, "CustomerName")` and `DataGridView.DataPropertyName = "UnitPrice"` inspect properties dynamically via `TypeDescriptor.GetProperties(...)`. Trimming strips "unused" DTO properties, rendering blank grid columns or throwing `ArgumentException: Cannot bind to the property` exclusively in published Release builds!
2. **WPF XAML `{Binding Path=...}` & `DataTemplate` Resolution:** XAML binding paths, `ValueConverter` reflection, and `PropertyGrid` inspectors fail silently or crash at runtime when navigating screens not hit during trivial startup tests.
3. **`.resx` Typed Resources & Serialization:** Custom control serialization, `ComponentResourceManager`, and third-party UI suites (DevExpress, Telerik, Syncfusion, ReportViewer/RDLC) reflect heavily over assembly metadata.

**Safe Size/Startup Alternatives:**
- Use **Framework-Dependent** builds + installer prerequisite bootstrapper (drops app download size under 15 MB).
- Or use **Velopack / MSIX delta updates** so users download the ~70 MB compressed runtime once and only 1-3 MB binary diffs on subsequent releases, paired with `<PublishReadyToRun>true</PublishReadyToRun>` for snappy startup.

---

## 3. Architecture Bitness (`x86` vs `x64` vs `AnyCPU`) & Native/COM Bundling

A 64-bit Windows OS runs an `AnyCPU` process (with `Prefer32Bit=false`, the default in modern `.NET` SDKs) as a **64-bit process**, which **cannot load 32-bit DLLs or 32-bit in-process COM servers**!

### Audit Native & COM Dependencies Before Choosing RID
Force `<PlatformTarget>x86</PlatformTarget>` and `<RuntimeIdentifier>win-x86</RuntimeIdentifier>` whenever the desktop app depends on:
- 32-bit Microsoft Office / Excel / Outlook / Word PIA COM interop on machines running 32-bit Office installs (note: out-of-process COM `.exe` servers cross bitness boundaries, whereas in-process `.dll`/`.ocx` ActiveX controls **cannot**!).
- 32-bit `Microsoft.Jet.OLEDB.4.0` (only exists in 32-bit!) or 32-bit `Microsoft.ACE.OLEDB.12.0`.
- Legacy 32-bit vendor SDKs (QuickBooks Desktop SDK `Interop.QBFC`, Zebra/POS OPOS drivers, TWAIN scanner drivers, 32-bit Crystal Reports runtime, custom C++/VB6 DLLs via `DllImport`).

**Other Native Desktop Dependencies to Verify in `publish/` Output:**
- **WebView2 (`Microsoft.Web.WebView2`):** Verify `WebView2Loader.dll` for the target RID (`runtimes\win-x64\native\WebView2Loader.dll` or flattened in publish output) is present and Evergreen WebView2 Runtime bootstrapper is checked by the installer.
- **`Microsoft.Data.SqlClient.SNI` / `SQLite.Interop.dll` / `e_sqlite3.dll`:** Confirm native SNI/SQLite binaries exist in the published folder before packaging.
- **VC++ Redistributable (`vcruntime140.dll`):** When using native C++/CLI or CefSharp/SkiaSharp/PDFium libraries, bundle the matching x86/x64 Visual C++ Redistributable check in the installer.

---

## 4. Choosing the Right Windows Desktop Installer Technology

| Requirement | Recommended Packaging | Why |
| :--- | :--- | :--- |
| Fast auto-updating modern `.NET` WinForms/WPF app (external or internal users, no admin rights) | **Velopack** | Installs to `%LOCALAPPDATA%` in <2 seconds with zero UAC prompt, binary delta updates, clean shortcuts/uninstaller, C# & VB.NET friendly |
| Classic internal corporate WinForms app hosted on `\\fileserver\Apps\` or IIS intranet | **ClickOnce** | Built directly into Visual Studio / MSBuild (`/t:publish`), automatic update check on launch, zero extra packaging tooling |
| Enterprise IT managed deployment via Intune / SCCM / Group Policy (`Program Files`) | **WiX Toolset (v4/v5 MSI)** or **MSIX** | True Windows Installer `.msi` / `.msix` integration, machine-wide install, enterprise silent flags (`msiexec /i App.msi /qn`) |

---

## 5. ClickOnce Publishing & Authenticode Signing Playbook

### Modern `.NET` ClickOnce CLI Flow (`net8.0-windows`)
 unlike `.NET Framework` where `msbuild /t:publish` did everything in one step, modern SDK-style ClickOnce uses a `.pubxml` profile + `mage.exe` (or Visual Studio `msbuild /t:publish /p:PublishProfile=ClickOnceProfile`):

1. **Always Sign with a Real Organization Authenticode Certificate + Timestamp Server:**
   - Unsigned or expired self-signed `.pfx` certificates trigger scary **Microsoft Defender SmartScreen** blocks and break ClickOnce auto-updates whenever the cert thumbprint changes without proper publisher continuity!
   - Never commit `.pfx` private keys or passwords to Git; inject the base64 PFX or Azure Trusted Signing / Key Vault HSM credentials solely inside the CI release job.

```powershell
# Sign compiled app binary AND installer/manifests with SHA-256 + RFC 3161 Timestamp
signtool.exe sign `
  /fd SHA256 `
  /td SHA256 `
  /tr "http://timestamp.digicert.com" `
  /f "$env:RUNNER_TEMP\codesign.pfx" `
  /p "$env:CODESIGN_PFX_PASSWORD" `
  ".\publish\ErpDesktopClient.exe"
```

2. **SMB File Share Permissions (`\\fileserver\Apps\ErpClient\`):**
   - Grant **`Read & Execute`** to `Domain Users`, and restrict **`Modify` / `Write`** strictly to the CI/CD release service account (so a single infected workstation cannot trojanize the shared `.exe` for the whole company).

### Production ClickOnce `.pubxml` Template (`Properties\PublishProfiles\ClickOnceProfile.pubxml`)

```xml
<Project>
  <PropertyGroup>
    <ApplicationRevision>0</ApplicationRevision>
    <ApplicationVersion>2.4.1.*</ApplicationVersion>
    <Configuration>Release</Configuration>
    <CreateWebPageOnPublish>true</CreateWebPageOnPublish>
    <GenerateManifests>true</GenerateManifests>
    <Install>true</Install>
    <InstallFrom>Unc</InstallFrom>
    <InstallUrl>\\fileserver.corp.internal\Apps\ErpDesktopClient\</InstallUrl>
    <IsRevisionIncremented>true</IsRevisionIncremented>
    <MapFileExtensions>true</MapFileExtensions>
    <OpenBrowserOnPublish>false</OpenBrowserOnPublish>
    <Platform>Any CPU</Platform>
    <PublishDir>bin\Release\net8.0-windows\app.publish\</PublishDir>
    <PublishProtocol>ClickOnce</PublishProtocol>
    <PublishReadyToRun>true</PublishReadyToRun>
    <PublishSingleFile>false</PublishSingleFile>
    <PublishTrimmed>false</PublishTrimmed>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <SelfContained>false</SelfContained>
    <SignManifests>true</SignManifests>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UpdateEnabled>true</UpdateEnabled>
    <UpdateMode>Foreground</UpdateMode>
  </PropertyGroup>
</Project>
```

---

## 6. Velopack, MSIX Virtualization Traps & WiX Enterprise MSI

### Velopack Bootstrapper & Background Update Check (C#)

```csharp
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Velopack;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Exit immediately during Velopack install/uninstall/shortcut lifecycle hooks
        VelopackApp.Build().Run();

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    public static async Task CheckAndApplyUpdatesAsync(string httpsFeedOrUncPath)
    {
        var mgr = new UpdateManager(httpsFeedOrUncPath);
        if (!mgr.IsInstalled) return; // Skip during local F5 Visual Studio debugging

        var newVersion = await mgr.CheckForUpdatesAsync();
        if (newVersion is null) return;

        await mgr.DownloadUpdatesAsync(newVersion);
        mgr.ApplyUpdatesAndRestart(newVersion);
    }
}
```

### WiX Toolset v4/v5 MSI Guidelines for Enterprise IT (Intune / SCCM)
- Keep a stable `UpgradeCode` GUID across all versions of an application so Windows Installer performs clean `<MajorUpgrade DowngradeErrorMessage="..." />` replacements instead of leaving duplicate side-by-side entries in `Apps & Features`.
- Harvest self-contained publish folders deterministically (`<Files Include="$(var.PublishDir)\**" />` in WiX v4/v5!) and support silent installation (`msiexec /i AppSetup.msi /qn /norestart /l*v install.log`).

### Crucial MSIX Gotcha for Legacy WinForms Apps (File & Registry Virtualization!)
MSIX installs applications into a **read-only, immutable** folder under `C:\Program Files\WindowsApps\...` and virtualizes writes to `%LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalCache\`:
- Any legacy C# or VB.NET WinForms code executing `File.WriteAllText(Path.Combine(Application.StartupPath, "settings.xml"), ...)` or modifying `App.exe.config` in place **throws `UnauthorizedAccessException`** under MSIX!
- Before packaging an existing WinForms app as MSIX, verify all mutable user config, SQLite DBs, and log files write to `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)` rather than `Application.StartupPath` or `AppDomain.CurrentDomain.BaseDirectory`.

---

## 7. Production Desktop Crash Telemetry & Local Mini-Dumps

Unlike web servers where `ILogger` streams directly to Seq/Application Insights, desktop crashes disappear unless captured explicitly on startup:

1. **Wire All Unhandled Exception Hooks in `Program.cs` / `ApplicationEvents.vb`:**
   - `Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)` + `Application.ThreadException` (WinForms UI thread exceptions)
   - `DispatcherUnhandledException` (WPF UI thread exceptions)
   - `AppDomain.CurrentDomain.UnhandledException` (background thread fatal crashes)
   - `TaskScheduler.UnobservedTaskException` (faulted fire-and-forget tasks)

```csharp
public static void RegisterGlobalDesktopCrashHandlers(Action<Exception, string> logSanitizedCrash)
{
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
    Application.ThreadException += (_, e) => logSanitizedCrash(e.Exception, "UIThread");
    AppDomain.CurrentDomain.UnhandledException += (_, e) =>
    {
        if (e.ExceptionObject is Exception ex) logSanitizedCrash(ex, "AppDomainFatal");
    };
    TaskScheduler.UnobservedTaskException += (_, e) =>
    {
        logSanitizedCrash(e.Exception, "UnobservedTask");
        e.SetObserved();
    };
}
```

2. **Sanitize Crash Reports:** Write structured crash logs (including `AssemblyInformationalVersion`, OS version, bitness `Environment.Is64BitProcess`, and full PDB-backed stack trace) to `%LOCALAPPDATA%\<Company>\<App>\Logs\`, stripping connection strings and bearer tokens.
3. **Windows WER `LocalDumps` for Native/GDI+ Crashes:** Document a diagnostic `.reg` script enabling `HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\<YourApp.exe>` (`DumpType=2` mini-dump with heap or `1` mini-dump) when troubleshooting intermittent native COM or GDI+ `AccessViolationException` crashes that bypass managed `catch` blocks.
