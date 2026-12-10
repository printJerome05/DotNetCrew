# VB.NET Test Projects, Headless WinForms MVP Fakes, Characterization Testing & `FlaUI`

## Table of Contents
1. [Authoring Idiomatic VB.NET `xUnit` & `MSTest` Projects (`Option Strict On`)](#1-authoring-idiomatic-vbnet-xunit--mstest-projects-option-strict-on)
2. [Testing WinForms Without Message-Loop Hangs: Passive-View MVP & `IView` Fakes](#2-testing-winforms-without-message-loop-hangs-passive-view-mvp--iview-fakes)
3. [Headless `BindingSource`, `ErrorProvider` & `DataTable` State Verification](#3-headless-bindingsource-errorprovider--datatable-state-verification)
4. [Golden-Master / Characterization Testing Before Legacy VB.NET Refactoring](#4-golden-master--characterization-testing-before-legacy-vbnet-refactoring)
5. [`FlaUI` Desktop UI Smoke Automation (Windows UIA3)](#5-flaui-desktop-ui-smoke-automation-windows-uia3)

---

## 1. Authoring Idiomatic VB.NET `xUnit` & `MSTest` Projects (`Option Strict On`)

VB.NET is a first-class citizen across `xUnit`, `NUnit`, and `MSTest`. Never force a team maintaining a 100% VB.NET solution to add a C# test project unless they explicitly ask—keeping tests in `Option Strict On` VB.NET verifies **VB-specific overload resolution, optional parameter defaults, and `CLSCompliant` visibility**!

### SDK-Style VB.NET Test Project Template (`.vbproj` Targeting `net8.0-windows` or `net48`)
Yes—SDK-style `.vbproj` files can target `<TargetFramework>net48</TargetFramework>` cleanly so `dotnet test` builds and executes `.NET Framework 4.8` VB.NET tests directly from the CLI!

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <RootNamespace>Erp.Billing.Tests</RootNamespace>
    <OptionStrict>On</OptionStrict>
    <OptionExplicit>On</OptionExplicit>
    <OptionInfer>On</OptionInfer>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>
</Project>
```

### Critical VB.NET Test Syntax Rules
1. **Angle-Bracket Attributes:** VB.NET uses `<Fact>`, `<Theory>`, `<InlineData(...)>` (or `<TestClass>`, `<TestMethod>`, `<DataRow(...)>` in MSTest).
2. **`Decimal` Literals Inside `<InlineData>`:** Note that CLR attributes do **not** allow `Decimal` constants directly in metadata attributes (`BC30059: Constant expression is required` / attribute type restriction in older compilers). In xUnit `<InlineData>`, pass `Double` or `String` (`<InlineData("1250.75", "0.0825", "1353.94")>`) and parse via `Decimal.Parse(raw, CultureInfo.InvariantCulture)`, OR use **`<Theory>` + `<MemberData(NameOf(PricingCases))>`** (`Public Shared Iterator Function PricingCases() As IEnumerable(Of Object())`) which supports native `Decimal` (`1250.75D`) with full precision!
3. **Async Test Signatures:** Always write `Public Async Function Method_Scenario_Expected() As Task`—**never** `Public Async Sub`! An `Async Sub` test method causes xUnit/MSTest to mark the test green the instant the first `Await` yields, completely ignoring subsequent assertion failures!
4. **Reference Equality vs Value Equality:** In VB.NET assertions or custom fakes, remember `Assert.Same(expectedObj, actualObj)` corresponds to `Is` reference identity, whereas `Assert.Equal(expectedVal, actualVal)` tests value equality.

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Collections.Generic
Imports Xunit

Public Class FreightSurchargeCalculatorTests
    Public Shared ReadOnly Property TieredCases As IEnumerable(Of Object())
        Get
            Return New List(Of Object()) From {
                New Object() {0D, False, 0D},
                New Object() {499.99D, False, 35.00D},
                New Object() {500.00D, False, 0D},
                New Object() {250.00D, True, 60.00D}
            }
        End Get
    End Property

    <Theory>
    <MemberData(NameOf(TieredCases))>
    Public Sub CalculateFreight_BoundaryWeights_ReturnsExactDecimalFee(
        orderSubtotal As Decimal,
        isHazmat As Boolean,
        expectedFee As Decimal)

        Dim sut As New FreightSurchargeCalculator()
        Dim actual As Decimal = sut.Calculate(orderSubtotal, isHazmat)
        Assert.Equal(expectedFee, actual)
    End Sub
End Class
```

---

## 2. Testing WinForms Without Message-Loop Hangs: Passive-View MVP & `IView` Fakes

### Why Instantiating Real `Form` Classes in Unit Tests Fails at Scale
Creating `new FrmInvoiceEntry()` inside 300 unit tests:
- Allocates thousands of native Win32 `HWND` and GDI+ handles inside the test runner process, risking the 10,000 handle crash mid-suite.
- Hangs CI pipelines forever (`Session 0` non-interactive agent) the moment any code path triggers `MessageBox.Show(...)` or modal `ShowDialog()`.
- Couples business rules to private `txtPrice_Leave` and `dgvLines_CellValueChanged` event signatures.

### The Passive-View MVP Seam (`IView` + `Presenter` + `IDialogService`)
Keep the `.Designer.cs` / `.Designer.vb` Form thin: the Form implements an interface (`IInvoiceEntryView`), forwards UI events to `InvoiceEntryPresenter`, and routes modal confirmations through an injected `IUserDialogService`. Your unit tests instantiate **only** `InvoiceEntryPresenter` + an in-memory `FakeInvoiceEntryView`—running 500 WinForms workflow tests in **< 120 ms** on any headless CI runner with zero Win32 handles!

```vbnet
' Production Seam Interfaces:
Public Interface IUserDialogService
    Function ConfirmWarning(title As String, message As String) As Boolean
    Sub ShowError(title As String, message As String)
End Interface

Public Interface IStockAdjustmentView
    Property SkuCode As String
    Property AdjustmentDelta As Integer
    Property ReasonNotes As String
    Property IsSaveEnabled As Boolean
    Property FieldValidationError As String
    Event SaveRequested As EventHandler
End Interface

' Fast In-Memory Fake View in Test Project (Zero WinForms HWND dependency!):
Public NotInheritable Class FakeStockAdjustmentView
    Implements IStockAdjustmentView

    Public Property SkuCode As String = "" Implements IStockAdjustmentView.SkuCode
    Public Property AdjustmentDelta As Integer Implements IStockAdjustmentView.AdjustmentDelta
    Public Property ReasonNotes As String = "" Implements IStockAdjustmentView.ReasonNotes
    Public Property IsSaveEnabled As Boolean = True Implements IStockAdjustmentView.IsSaveEnabled
    Public Property FieldValidationError As String Implements IStockAdjustmentView.FieldValidationError

    Public Event SaveRequested As EventHandler Implements IStockAdjustmentView.SaveRequested

    Public Sub SimulateSaveClick()
        RaiseEvent SaveRequested(Me, EventArgs.Empty)
    End Sub
End Class
```

---

## 3. Headless `BindingSource`, `ErrorProvider` & `DataTable` State Verification

When you *do* need a targeted WinForms component integration test (for example, verifying `BindingSource` filtering, `CurrencyManager` current-row selection, or `INotifyDataErrorInfo` binding on `net8.0-windows` / `net48`):
1. **Always wrap any instantiated `Control`, `Form`, or `BindingSource` inside `Using ... End Using` (`using`)** so native handles are deterministically destroyed at the end of the `[Fact]`!
2. Do **not** call `form.Show()` unless layout/handle creation is explicitly under test; if `HWND` creation is required (e.g., `DataGridView` column auto-binding only materializes once a handle exists or `BindingContext = new BindingContext()` is assigned!), assign `dgv.BindingContext = new BindingContext()` in memory or call `var _ = form.Handle;` inside `using var form = new ...` without entering a blocking modal message loop.
3. Mark WinForms handle-creating test classes with single-threaded apartment semantics when COM/Clipboard/DragDrop controls (`RichTextBox`, `WebBrowser`, ActiveX) are touched:
   - **NUnit:** `[Apartment(ApartmentState.STA)]`
   - **MSTest:** `[STATestClass]` / `[STATestMethod]`
   - **xUnit:** Install `Xunit.StaFact` and mark `[StaFact]` / `[StaTheory]` ONLY on the specific UI-handle tests that require `STA`!

---

## 4. Golden-Master / Characterization Testing Before Legacy VB.NET Refactoring

When tasked with refactoring a 2,500-line legacy VB.NET `FrmPayrollRun.vb` or `ModTaxEngine.vb` that has **zero specifications and zero existing tests**:
1. **Never edit the legacy formula first!** Find or introduce the smallest non-invasive seam (e.g., change a `Private Function ComputeRow(...)` to `Friend Function ComputeRow(...)` and add `<Assembly: InternalsVisibleTo("Payroll.Tests")>` in `AssemblyInfo.vb` / `.vbproj`).
2. Feed a deterministic Cartesian grid of realistic historical inputs (e.g., 30 combinations of filing status, overtime hours, pre-tax deductions, and `DBNull` optional fields) through the untouched legacy method.
3. Record the exact serialized outputs (`JsonSerializer.Serialize` with `WriteIndented = true` or deterministic CSV lines) as an approved **Golden-Master baseline** (first prototyped in `./scratch/golden-master/` and committed into the test project's `Baselines/` fixtures).
4. During refactoring (`Option Strict On` cleanup, extracting services, or porting VB.NET -> C#), run the Golden-Master test after **every single structural edit**. Any 1-cent rounding drift (`MidpointRounding.ToEven` vs `AwayFromZero`—remember VB `Math.Round(2.5D, 0)` uses Banker's `ToEven` -> `2D`, whereas SQL `ROUND` or custom helpers may differ!) immediately lights up Red with the exact input tuple!

---

## 5. `FlaUI` Desktop UI Smoke Automation (Windows UIA3)

Reserve full desktop UI automation (`FlaUI.UIA3`) strictly for **3-5 critical end-to-end smoke paths** (e.g., Login -> Create Invoice -> Print Preview) on an interactive Windows desktop session:
- Always set stable **`Control.Name`** (which WinForms maps directly to UIA `AutomationId`!) and `AccessibleName` in `.Designer.cs` / `.Designer.vb`; locate elements via `window.FindFirstDescendant(cf => cf.ByAutomationId("txtCustomerCode"))` rather than fragile screen pixel coordinates!
- Launch and deterministically kill/close the target `.exe` inside `try / finally` (`using var automation = new UIA3Automation(); using var app = Application.Launch(exePath);`) and use `Retry.WhileNull(...)` with explicit timeouts instead of `Thread.Sleep`.
