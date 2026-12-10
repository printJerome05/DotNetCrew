# Runtime Assembly Binding, Architecture Bitness, IIS Startup & VB.NET Cast Crashes

## Table of Contents
1. [`BadImageFormatException`: `x86` vs `x64` vs `AnyCPU` + `Prefer32Bit` Matrix](#1-badimageformatexception-x86-vs-x64-vs-anycpu--prefer32bit-matrix)
2. [`FileLoadException` & `FileNotFoundException`: `.NET Fx` `bindingRedirect` vs Modern `AssemblyLoadContext`](#2-fileloadexception--filenotfoundexception-net-fx-bindingredirect-vs-modern-assemblyloadcontext)
3. [IIS `HTTP Error 500.30` & `502.5` ANCM Startup Crash Triage](#3-iis-http-error-50030--5025-ancm-startup-crash-triage)
4. [`TypeInitializationException` & `ReflectionTypeLoadException` Unwrapping](#4-typeinitializationexception--reflectiontypeloadexception-unwrapping)
5. [VB.NET Runtime Conversion Traps (`InvalidCastException`, `DBNull`, `Nothing` Value Types)](#5-vbnet-runtime-conversion-traps-invalidcastexception-dbnull-nothing-value-types)

---

## 1. `BadImageFormatException`: `x86` vs `x64` vs `AnyCPU` + `Prefer32Bit` Matrix

### Signature Exception
> `System.BadImageFormatException: Could not load file or assembly '...' or one of its dependencies. An attempt was made to load a program with an incorrect format.`
> *(Or COM `REGDB_E_CLASSNOTREG` `0x80040154` when a 64-bit process tries to activate a 32-bit in-proc ActiveX/COM `.ocx`/`.dll`!)*

### Why `AnyCPU` Still Crashes on 64-Bit Windows
 Windows **never** mixes 32-bit (`x86`) and 64-bit (`x64`) DLLs inside the same OS process. The **entry-point `.exe`** (or IIS AppPool `w3wp.exe` bitness) permanently locks the process bitness at launch:

| Entry `.exe` / Host Setting | Actual Process Bitness on 64-bit Windows | Loads `AnyCPU` Class Lib? | Loads `x86`-Only DLL / 32-bit Access/Crystal/COM? | Loads `x64`-Only Native DLL? |
| :--- | :--- | :--- | :--- | :--- |
| `<PlatformTarget>AnyCPU</PlatformTarget>` + `<Prefer32Bit>true</Prefer32Bit>` *(Legacy VS WinForms `.NET Fx` default!)* | **32-bit (`x86` WOW64)** | Yes | **Yes** | **CRASH (`BadImageFormatException`)** |
| `<PlatformTarget>AnyCPU</PlatformTarget>` + `<Prefer32Bit>false</Prefer32Bit>` *(Modern `.NET 8+` default)* | **64-bit (`x64`)** | Yes | **CRASH (`BadImageFormatException` / `0x80040154`)** | **Yes** |
| `<PlatformTarget>x86</PlatformTarget>` *(or IIS AppPool `Enable 32-Bit Applications = True`)* | **32-bit (`x86`)** | Yes | **Yes** | **CRASH** |
| `<PlatformTarget>x64</PlatformTarget>` *(or IIS AppPool `Enable 32-Bit Applications = False`)* | **64-bit (`x64`)** | Yes | **CRASH** | **Yes** |

### Diagnostic Checklist
1. Inspect every `.csproj` and `.vbproj` in the dependency chain for `<PlatformTarget>` and `<Prefer32Bit>` (especially under `Debug|AnyCPU` vs `Release|AnyCPU`—a common horror is `Debug` compiling `x86` while `Release` compiles `AnyCPU`!).
2. If integrating 32-bit legacy COM (e.g., QBFC QuickBooks SDK, 32-bit `Microsoft.ACE.OLEDB.12.0`, SAP Crystal Reports 32-bit, hardware serial `.dll`), explicitly lock the executable `.csproj`/`.vbproj` to `<PlatformTarget>x86</PlatformTarget>` across **all** configurations (`Directory.Build.props` or root PropertyGroup) rather than relying on fragile `Prefer32Bit` defaults.
3. Also note: `BadImageFormatException` can occur if `.NET Framework 4.x` tries to `Assembly.LoadFrom` a `.NET 8.0` assembly (metadata version mismatch) or a corrupt/zero-byte DLL truncated during deployment!

---

## 2. `FileLoadException` & `FileNotFoundException`: `.NET Fx` `bindingRedirect` vs Modern `AssemblyLoadContext`

### Legacy `.NET Framework 4.x` (`App.config` / `Web.config`)
> `System.IO.FileLoadException: Could not load file or assembly 'System.Runtime.CompilerServices.Unsafe, Version=4.0.4.1, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a' or one of its dependencies. The located assembly's manifest definition does not match the assembly reference.`

**Why this happens:** Library A was compiled against `Unsafe 4.0.4.1`, Library B brought `Unsafe 6.0.0.0` into `bin\`, and the `.NET Framework` CLR strictly refuses to substitute strong-named assembly versions without an explicit `<bindingRedirect>` in **the entry-point executable's** `App.config` (or `Web.config`, or `<TestProject>.dll.config`).
- **Trap 1:** Putting `<bindingRedirect>` inside a Class Library's `App.config` does **nothing** at runtime—only the host `.exe.config` / `Web.config` is read by the CLR!
- **Trap 2:** Note that **assembly version** (`AssemblyVersion` attribute inside DLL metadata) frequently differs from **NuGet package version** (e.g., NuGet `System.Text.Json 8.0.5` may carry `AssemblyVersion=8.0.0.0`!). Always verify exact `[System.Reflection.AssemblyName]::GetAssemblyName("bin\Release\Foo.dll").Version` in PowerShell before hand-editing `<newVersion>`!
- **Auto-Generation Fix in `.csproj` / `.vbproj`:**
  ```xml
  <PropertyGroup>
    <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>
    <GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>
  </PropertyGroup>
  ```

### Modern `.NET 8/9/10` (`deps.json` & Plugin `AssemblyLoadContext`)
Modern `.NET` automatically resolves the highest minor/major version recorded in `<App>.deps.json` without XML binding redirects, **except** in dynamic plugin systems:
- Using `Assembly.LoadFile(path)` loads a second copy of a shared contract DLL into an anonymous load context! Even though both types are named `MyCompany.Abstractions.IPlugin`, `(IPlugin)Activator.CreateInstance(pluginType)` throws **`InvalidCastException: Unable to cast object of type 'PluginA' to type 'IPlugin'`** because `typeof(IPlugin)` in the host and `typeof(IPlugin)` in the isolated context have different `AssemblyLoadContext` identities!
- **Fix:** Subclass `AssemblyLoadContext`, exclude shared contract assemblies from the plugin's `bin` output (`<Private>false</Private>` / `<ExcludeAssets>runtime</ExcludeAssets>`), and return `null` from `Load(AssemblyName)` for shared host contracts so they unify to `AssemblyLoadContext.Default`.

---

## 3. IIS `HTTP Error 500.30` & `502.5` ANCM Startup Crash Triage

### What the HTTP Codes Actually Mean
- **`HTTP Error 500.30 - ASP.NET Core app failed to start` (In-Process hosting, `.NET Core 3.1` / `.NET 8+` default):** `w3wp.exe` loaded the ASP.NET Core Module (`aspnetcorev2.dll`) and invoked `Program.Main`, which threw an unhandled exception before `app.Run()` finished binding.
- **`HTTP Error 500.31 - Failed to load ASP.NET Core runtime`:** The target server is missing the exact **ASP.NET Core Hosting Bundle** runtime major/minor train required by `<App>.runtimeconfig.json` (or `Enable 32-Bit Applications = True` in IIS while only the `x64` runtime is installed!).
- **`HTTP Error 502.5 - Process Failure` (Out-of-Process hosting):** `dotnet.exe` (or self-contained `MyApp.exe`) crashed immediately before Kestrel opened its loopback port.

### Fastest 3-Step Forensic Triage (Never Guess Blindly on IIS)
1. **Run Directly from CLI in the Published Folder:**
   Open PowerShell in the IIS physical path, set `$env:ASPNETCORE_ENVIRONMENT="Production"`, and run `dotnet .\MyWebApp.dll`. 90% of `500.30` errors immediately print the exact stack trace (`SqlException` in startup seed, missing `Jwt:SigningKey` in `OptionsValidationException`, malformed `appsettings.Production.json` trailing comma, or DI lifetime `InvalidOperationException: Cannot consume scoped service from singleton`).
2. **Check Windows Application Event Log:**
   `Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='IIS AspNetCore Module V2'} -MaxEvents 10 | Format-List TimeCreated, Message`
3. **Temporarily Enable `stdoutLogEnabled` in Published `web.config`:**
   ```xml
   <aspNetCore processPath="dotnet" arguments=".\MyWebApp.dll"
               stdoutLogEnabled="true" stdoutLogFile=".\logs\stdout"
               hostingModel="inprocess" />
   ```
   Ensure the `./logs` directory exists and the IIS AppPool identity (`IIS AppPool\<PoolName>`) has **Modify/Write** NTFS permission on `./logs`, reproduce once, read the log, and flip `stdoutLogEnabled="false"` back afterward (leaving stdout logging on in production degrades throughput and fills disks!).

---

## 4. `TypeInitializationException` & `ReflectionTypeLoadException` Unwrapping

- **`TypeInitializationException: The type initializer for 'Foo.AppConfig' threw an exception`:**
  - Static constructors (`static Foo()` in C# / `Shared Sub New()` in VB.NET) and `static readonly` / `Shared ReadOnly` field initializers execute **at most once per AppDomain**.
  - If the static initializer throws (e.g., reading a missing `ConfigurationManager.AppSettings["Key"]` on first access), the CLR **caches the `TypeInitializationException` permanently**! Every subsequent call to `Foo` throws `TypeInitializationException` without re-running the static constructor. Always inspect `ex.InnerException` from the *first* crash and move fallible I/O or config parsing out of static constructors into DI-validated `IOptions<T>`.
- **`ReflectionTypeLoadException` (MEF, AutoMapper, MediatR, Assembly Scanning):**
  - `ex.Message` uselessly says `"Unable to load one or more of the requested types. Retrieve the LoaderExceptions property for more information."` Always log `string.Join(" | ", ex.LoaderExceptions.Select(le => le?.Message))` to reveal the actual missing transitive DLL!

---

## 5. VB.NET Runtime Conversion Traps (`InvalidCastException`, `DBNull`, `Nothing` Value Types)

Legacy VB.NET codebases—especially files migrated from VB6 or compiled with `Option Strict Off`—fail at runtime with **`System.InvalidCastException`** where C# would fail at compile time:

1. **`DBNull.Value` Is NOT `Nothing`!**
   - Reading `Dim creditLimit As Decimal = CDec(row("CreditLimit"))` or `CStr(reader("Notes"))` throws:
     `InvalidCastException: Conversion from type 'DBNull' to type 'Decimal' is not valid.`
   - Even `If row("CreditLimit") IsNot Nothing` evaluates to **`True`** when the SQL column is `NULL`, because `DBNull.Value` is a real singleton object instance, not a null reference!
   - **Fix:** Use `If Not row.IsNull("CreditLimit") Then` (`DataRow`), `If Not reader.IsDBNull(ordinal) Then` (`DbDataReader`), or `Convert.IsDBNull(val)`.
2. **Empty String `""` to Numeric (`CDec("")`, `CInt("")`) Under `Option Strict Off`:**
   - Passing an empty `txtQty.Text` (`""` or whitespace) to `CInt(txtQty.Text)` or implicit numeric assignment throws:
     `InvalidCastException: Conversion from string "" to type 'Integer' is not valid.`
   - Note that legacy `Val("1,250.00")` silently stops parsing at the comma and returns **`1.0`**, corrupting financial totals without throwing! Always use `Decimal.TryParse(txtAmount.Text, NumberStyles.Number, CultureInfo.CurrentCulture, amount)`.
3. **VB.NET `If(condition, trueVal, falseVal)` vs Legacy `IIf(condition, truePart, falsePart)`:**
   - `IIf(...)` is a normal library function (`Interaction.IIf`), NOT a short-circuiting operator! Both `truePart` and `falsePart` are **eagerly evaluated** before calling `IIf`, so `IIf(customer Is Nothing, "N/A", customer.Name)` **always throws `NullReferenceException`** when `customer Is Nothing`! Replace `IIf` with the true short-circuiting operator `If(customer Is Nothing, "N/A", customer.Name)`.
4. **VB.NET `Nothing` Assigned to `Nullable(Of T)` in Ternary Expressions:**
   - In VB.NET, `If(hasDiscount, 0.15D, Nothing)` infers the return type as non-nullable **`Decimal`** (where `Nothing` means `0D`, NOT `Nullable(Of Decimal)` null!). Explicitly type the null branch: `If(hasDiscount, CType(0.15D, Decimal?), Nothing)`.

---

## 6. Assembly Binding Diagnostics & VB.NET Safe Data-Reader Extensions

### Diagnosing Which Exact DLL Path & Version Loaded at Runtime
When `FileLoadException` or `MissingMethodException` strikes (e.g., `Method not found: 'Void Microsoft.Extensions.Logging...'` due to diamond NuGet version skew):

1. **Inspect Physical DLL `AssemblyVersion` vs `FileVersion` in PowerShell (Zero Guesswork):**
   ```powershell
   Get-ChildItem -LiteralPath ".\bin\Release" -File |
       Where-Object { $_.Extension -ieq ".dll" } |
       ForEach-Object {
           try {
               $an = [System.Reflection.AssemblyName]::GetAssemblyName($_.FullName)
               [PSCustomObject]@{
                   File            = $_.Name
                   AssemblyVersion = $an.Version.ToString()
                   ProcessorArch   = $an.ProcessorArchitecture.ToString()
                   PublicKeyToken  = ($an.GetPublicKeyToken() | ForEach-Object { $_.ToString("x2") }) -join ""
               }
           } catch {
               [PSCustomObject]@{ File = $_.Name; AssemblyVersion = "NATIVE_OR_UNMANAGED"; ProcessorArch = "Unknown"; PublicKeyToken = "" }
           }
       } | Format-Table -AutoSize
   ```
2. **Capture Failed Assembly Binds In-Process (`.NET Framework` & `.NET 8+`):**
   - On `.NET Framework 4.x`, attach a temporary diagnostic handler to `AppDomain.CurrentDomain.AssemblyResolve` (logging `args.Name` and `args.RequestingAssembly?.FullName`) or check Fusion Logs (`HKLM\Software\Microsoft\Fusion!EnableLog=1` only on isolated dev machines).
   - On modern `.NET 8+`, run with `$env:COREHOST_TRACE="1"; $env:COREHOST_TRACEFILE=".\scratch\host-trace.txt"` to trace exact `.deps.json` and native `runtimes/win-x64/native/` probing paths!

### Idiomatic `Option Strict On` VB.NET Safe `DataRow` / `IDataRecord` Helpers
Eliminate `InvalidCastException: Conversion from type 'DBNull'` permanently in legacy VB.NET ADO.NET layers using generic `Option Strict On` extension helpers:

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Data
Imports System.Runtime.CompilerServices

Public Module SafeDataRowExtensions
    <Extension()>
    Public Function GetValueOrDefault(Of T)(row As DataRow, columnName As String, Optional defaultValue As T = Nothing) As T
        If row Is Nothing Then Throw New ArgumentNullException(NameOf(row))
        If row.IsNull(columnName) Then Return defaultValue
        Dim raw As Object = row(columnName)
        If TypeOf raw Is T Then Return DirectCast(raw, T)
        Return DirectCast(Convert.ChangeType(raw, GetType(T), Globalization.CultureInfo.InvariantCulture), T)
    End Function

    <Extension()>
    Public Function GetNullableValue(Of T As Structure)(row As DataRow, columnName As String) As T?
        If row Is Nothing Then Throw New ArgumentNullException(NameOf(row))
        If row.IsNull(columnName) Then Return Nothing
        Dim raw As Object = row(columnName)
        If TypeOf raw Is T Then Return DirectCast(raw, T)
        Return DirectCast(Convert.ChangeType(raw, GetType(T), Globalization.CultureInfo.InvariantCulture), T)
    End Function
End Module
```

### IIS Deployment Quick-Check Matrix (`500.19` vs `500.30` vs `500.31` vs `502.5`)

| IIS HTTP Error | Substatus Meaning | Primary Root Cause |
| :--- | :--- | :--- |
| **`500.19`** | Invalid `web.config` XML section | ASP.NET Core Hosting Bundle (`aspnetcorev2`) is NOT installed on IIS, so `<aspNetCore>` is unrecognized, OR locked IIS config section. |
| **`500.30`** | ANCM In-Process Start Failure | `Program.Main` threw an exception (DI validation, missing `appsettings.json` secret, startup DB connection failure, or duplicate single-directory InProcess app in same AppPool!). |
| **`500.31`** | ANCM Failed to Find Runtime | Target `.NET` runtime version missing on server, or 32-bit AppPool (`enable32BitAppOnWin64="true"`) with only 64-bit `.NET` runtime installed. |
| **`502.5`** | ANCM Out-Of-Process Failure | `processPath` executable failed to start or crashed before binding `ASPNETCORE_URLS` loopback port. |

