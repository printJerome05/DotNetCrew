# `.NET Framework 4.x` to Modern `.NET 8/9/10` Incremental Migration Playbook

Never halt business delivery for a "big-bang" rewrite. Follow this staged, shippable upgrade sequence for both VB.NET and C# solutions.

---

## Stage 1: Convert Legacy Project Files to SDK-Style (Stay on `net48` First!)

Why? Upgrading the project file format FIRST gives you clean Git diffs, automatic globbing, `PackageReference` transitive dependency resolution, and `dotnet build` / `MSBuild` parity **with zero runtime risk**!

1. **Audit dependencies:** Inventory `packages.config`, GAC references (`System.Web`, `Microsoft.Office.Interop.*`), and `AssemblyInfo.vb`/`AssemblyInfo.cs`.
2. **Migrate `packages.config` -> `<PackageReference>`:** Pin top-level packages only (let NuGet resolve transitive deps), or adopt `Directory.Packages.props` for multi-project solutions.
3. **Convert `.vbproj` / `.csproj` to SDK-style (`<Project Sdk="Microsoft.NET.Sdk">`):**
   - Keep `<TargetFramework>net48</TargetFramework>` initially.
   - Set `<GenerateAssemblyInfo>false</GenerateAssemblyInfo>` if retaining legacy `My Project\AssemblyInfo.vb` / `Properties\AssemblyInfo.cs`, or migrate version attributes into the project file / `Directory.Build.props`.
   - For WinForms projects, set `<UseWindowsForms>true</UseWindowsForms>` and ensure `*.Designer.vb` / `*.resx` auto-nesting works cleanly (`<DependentUpon>` is automatic in modern SDKs!).
4. **Verify build & smoke test** via `MSBuild.exe` or `dotnet build`.

---

## Stage 2: Multi-Target Shared Class Libraries (`net48;net8.0`)

Before moving UI or host executables, make business logic and data libraries run on BOTH runtimes:
```xml
<PropertyGroup>
  <TargetFrameworks>net48;net8.0</TargetFrameworks>
  <OptionStrict>On</OptionStrict>
  <OptionExplicit>On</OptionExplicit>
</PropertyGroup>
```
Or target `netstandard2.0` if no modern-only APIs are required. Use conditional compilation only where genuinely necessary:
```vbnet
#If NET8_0_OR_GREATER Then
    ArgumentNullException.ThrowIfNull(request)
#Else
    If request Is Nothing Then Throw New ArgumentNullException(NameOf(request))
#End If
```

---

## Stage 3: Replace `.NET Framework`-Only APIs

| Legacy `.NET Framework 4.x` API | Modern `.NET 8/9/10` Replacement | Notes |
| :--- | :--- | :--- |
| `System.Data.SqlClient` | `Microsoft.Data.SqlClient` | Drop-in namespace change; watch default `Encrypt=True` (`TrustServerCertificate=True` for local dev certs). |
| `ConfigurationManager.AppSettings` / `ConnectionStrings` | `Microsoft.Extensions.Configuration` + `IOptions(Of T)` | Bridge gradually by reading `appsettings.json` alongside legacy config during transition. |
| `WebClient` / `HttpWebRequest` | `HttpClient` via `IHttpClientFactory` | Eliminates socket exhaustion and honors DNS refresh. |
| `BinaryFormatter` / `SoapFormatter` | `System.Text.Json` | `BinaryFormatter` is **disabled/removed** in .NET 8/9+ due to RCE security flaws. |
| `System.Web.HttpContext.Current` | `IHttpContextAccessor` / explicit method params | Move business logic off `HttpContext` completely into pure DTO inputs. |
| `System.Web.Mvc` / ASP.NET WebForms | ASP.NET Core MVC / Razor / Blazor + **YARP Strangler Proxy** | Place YARP in front of IIS legacy app and migrate routes module-by-module (`System.Web` adapters for shared session/auth if needed). |
| `Entity Framework 6` (EDMX) | **EF Core 8/9** + **Dapper** Hybrid | Scaffold DbContext from existing DB (`dotnet ef dbcontext scaffold`), keep existing table names/columns untouched. |
| `AppDomain` isolation | `AssemblyLoadContext` | For dynamic plugin loading in modern .NET. |
| `System.Drawing.Common` on Linux | `SixLabors.ImageSharp` / `SkiaSharp` | `System.Drawing.Common` is Windows-only on modern .NET (fine in Windows WinForms, broken in Linux Docker!). |

---

## Stage 4: Upgrade Host Apps (WinForms, Console, Windows Services, Web)

- **WinForms & WPF:** Switch TFM to `net8.0-windows` (or `net9.0-windows`), keep `<UseWindowsForms>true</UseWindowsForms>`, add `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>`, and verify any 3rd-party controls (DevExpress, Telerik, Syncfusion, RDLC `ReportViewerCore.WinForms`) have modern .NET packages.
- **VB.NET Application Framework (`Application.myapp`):** Modern .NET WinForms supports VB Application Framework (`<MyType>WindowsForms</MyType>`, `<StartupObject>`), OR you can migrate cleanly to an explicit `Sub Main()` hosting `Microsoft.Extensions.Hosting` DI container (`Host.CreateApplicationBuilder()`).
- **Platform Architecture (`x86` vs `x64`):** Legacy Access/Jet/ACE OLEDB drivers or 32-bit COM OCX controls force `<PlatformTarget>x86</PlatformTarget>`. Verify native DLL bitness before flipping to `x64` or `AnyCPU`!
