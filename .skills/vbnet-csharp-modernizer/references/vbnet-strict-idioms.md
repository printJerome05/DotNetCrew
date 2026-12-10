# VB.NET Enterprise Strict Idioms & Semantic Traps

This manual documents the highest-impact VB.NET semantics that differ from C# and frequently cause silent bugs in enterprise `.NET Framework 4.x` and Modern `.NET 8/9/10` applications.

---

## 1. Compiler Options Baseline

Always set project-wide defaults in `.vbproj`:
```xml
<PropertyGroup>
  <OptionExplicit>On</OptionExplicit>
  <OptionStrict>On</OptionStrict>
  <OptionInfer>On</OptionInfer>
  <OptionCompare>Binary</OptionCompare>
  <WarningsAsErrors>41999,42016,42017,42018,42019,42020,42021,42022,42032,42036</WarningsAsErrors>
</PropertyGroup>
```

Why?
- **`Option Explicit On`**: Prevents accidental variable creation from typos (`totalAmnt = 10` silently creating a new `Object` variable!).
- **`Option Strict On`**: Disallows late binding on `Object`, implicit narrowing conversions (`Double` -> `Integer` silently truncating/rounding), and accidental string-to-number coercion (`"12" + 3`).
- **`Option Infer On`**: Enables clean local type inference (`Dim orders = Await repo.GetAllAsync(ct)`) while remaining 100% statically typed.

### Isolating Legacy COM Late Binding Safely
When automating Excel/Word/Outlook without Primary Interop Assemblies (PIAs), NEVER turn `Option Strict Off` for the entire project. Isolate late binding into one tiny wrapper file:
```vbnet
Option Explicit On
Option Strict Off
Option Infer On

Imports System.Runtime.InteropServices

Friend NotInheritable Class ExcelLateBindBridge
    Friend Shared Sub SetCellValue(worksheet As Object, rowIndex As Integer, colIndex As Integer, value As Object)
        Dim cell As Object = Nothing
        Try
            cell = worksheet.Cells(rowIndex, colIndex)
            cell.Value2 = value
        Finally
            If cell IsNot Nothing AndAlso Marshal.IsComObject(cell) Then
                Marshal.FinalReleaseComObject(cell)
            End If
        End Try
    End Sub
End Class
```

---

## 2. `Nothing` vs `Nullable(Of T)` vs `DBNull.Value`

| Expression in VB.NET | Actual Behavior | Safe Idiom |
| :--- | :--- | :--- |
| `Dim d As Date = Nothing` | Evaluates to `#01/01/0001 12:00:00 AM#` (NOT null!) | `Dim d As Date? = Nothing` then check `d.HasValue` |
| `If s = Nothing Then` (on `String`) | **TRUE** for BOTH `Nothing` AND `""`! | Use `String.IsNullOrEmpty(s)` or `s Is Nothing` explicitly |
| `If obj <> Nothing Then` | Compiler error under `Option Strict On` for reference types | `If obj IsNot Nothing Then` |
| `row("Discount")` from ADO.NET | Returns `DBNull.Value` (NOT `Nothing`) | `If Convert.IsDBNull(row("Discount")) Then 0D Else Convert.ToDecimal(row("Discount"))` |
| `If(cond, val1, val2)` vs `IIf(...)` | **`IIf()` evaluates BOTH branches eagerly** (throws `DivideByZeroException`/`NullReferenceException`!) | **Always use the short-circuit `If(cond, a, b)` operator**—never legacy `IIf()` |

---

## 3. Boolean Short-Circuiting, Division & String Concatenation

- **Always use `AndAlso` and `OrElse`** for logical conditions (`If customer IsNot Nothing AndAlso customer.IsActive`). Plain `And` / `Or` are bitwise/eager operators and will evaluate the right-hand side even when the left-hand side is `False`/`True`.
- **String concatenation:** Always use `&` (or string interpolation `$"..."`), never `+`. Under legacy code, `+` attempts numeric addition if either operand is numeric.
- **Integer division:** `\` performs integer division (`7 \ 2 = 3`), whereas `/` always returns `Double` (`7 / 2 = 3.5`), which fails implicit assignment to `Integer` under `Option Strict On`.
- **Safe Casting:**
  - `DirectCast(obj, MyType)`: Fast runtime cast; throws `InvalidCastException` if wrong type (use when type is guaranteed).
  - `TryCast(obj, MyType)`: Reference types only; returns `Nothing` on mismatch (like C# `as`).
  - `CType(val, TargetType)` / `Convert.ToDecimal(...)`: Invokes type conversion operators/coercion.

---

## 4. `Async` / `Await`, Events & `WithEvents` Memory Hygiene

- **Non-event methods must return `Task` or `Task(Of T)`:**
  ```vbnet
  ' BAD — exceptions crash the process and callers cannot await completion
  Public Async Sub LoadInvoicesAsync()

  ' GOOD
  Public Async Function LoadInvoicesAsync(ct As CancellationToken) As Task(Of IReadOnlyList(Of InvoiceDto))
  ```
- **Event handlers only:** `Private Async Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click` is valid **only** when the entire body is wrapped in `Try ... Catch ex As Exception ... End Try`.
- **`WithEvents` / `AddHandler` Leak Trap:** Subscribing a short-lived WinForms `Form` to a long-lived Singleton service event via `AddHandler _bus.OrderUpdated, AddressOf OnOrderUpdated` (or `WithEvents` field referencing a singleton) pins the closed form in memory forever. Always call `RemoveHandler` or set the `WithEvents` field to `Nothing` inside `Dispose(disposing As Boolean)`.

---

## 5. Legacy `On Error GoTo` & `My` Namespace Pitfalls

- **Eliminate `On Error Resume Next` / `On Error GoTo`:** Replace with structured `Try ... Catch ex As SpecificException ... Finally` so exceptions are never silently swallowed and `Err.Number` global state is removed.
- **`My.Forms` Default Instances:** In WinForms VB.NET, accessing `FrmMain.Show()` uses a thread-static default instance hidden by the VB compiler. This breaks Dependency Injection, causes hard-to-diagnose state leakage across re-opens, and fails unit testing. Always construct explicit instances (`Using frm As New FrmInvoiceEditor(presenter) ... End Using`).
- **`My.Settings` vs `appsettings.json`:** On modern `.NET 8/9/10`, prefer `Microsoft.Extensions.Configuration` + `IOptions(Of T)` over `My.Settings` for non-user-scoped application settings and connection strings.
