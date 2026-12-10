# Distilled Rules — `vbnet-csharp-modernizer`

Curated high-signal VB.NET, polyglot interop, and `.NET Framework` modernization rules. Hard budget: **<= 120 lines**.

- **Strict VB Baseline:** Always enforce `<OptionStrict>On</OptionStrict>`, `<OptionExplicit>On</OptionExplicit>`, and `<OptionInfer>On</OptionInfer>` in `.vbproj`; isolate genuinely required COM late binding into a tiny dedicated `*LateBindBridge.vb` wrapper with `Marshal.FinalReleaseComObject`.
- **Short-Circuit Operators:** Always use `AndAlso` / `OrElse` (never bitwise `And` / `Or` for boolean guards) and `If(cond, a, b)` (never legacy eager `IIf()` which evaluates both branches and throws on `Nothing`/divide-by-zero).
- **VB `Nothing` & `DBNull` Precision:** Remember `Dim d As Date = Nothing` is `#01/01/0001#` (not null); use `Nullable(Of T)` for value-type nullability, `Is` / `IsNot` for reference checks, and `Convert.IsDBNull(...)` / `reader.IsDBNull(...)` for ADO.NET results.
- **No Non-Event `Async Sub`:** Return `Task` or `Task(Of T)` via `Async Function`; restrict `Async Sub` solely to top-level UI event handlers wrapped in `Try/Catch`.
- **No `My.Forms` Default Instances:** Instantiate WinForms explicitly (`New FrmOrder(presenter)`) so DI, isolation, and testability work cleanly without thread-static state leakage.
- **CLS-Compliant C# <-> VB Boundaries:** Avoid case-only member name collisions, unsigned integer public parameters, and `ref struct` public signatures on libraries shared between C# and VB.NET; always guard public arguments against `Nothing`/`null` because VB ignores C# NRT warnings.
- **Translation Traps:** Audit VB `For i = 0 To n` (inclusive), `CInt()` Banker's rounding vs C# truncation, `Dim arr(5)` (6 elements), `Mid` 1-based indexing, `Static` local variables, and implicit `<RootNamespace>` prefixing when converting VB <-> C#.
- **SDK-Style First Migration:** Upgrade legacy `.vbproj`/`.csproj` + `packages.config` to SDK-style `<PackageReference>` while staying on `net48` first, then multi-target (`net48;net8.0`) before moving host executables.
- **Eliminate `Application.DoEvents()` & `On Error Resume Next`:** Replace `DoEvents()` with `Async`/`Await` + button disable/finally guards, and replace `On Error` with structured `Try/Catch`.
- **Verify COM/Native Bitness:** Check 32-bit Access/Jet/OCX dependencies before changing `<PlatformTarget>` from `x86` to `x64`/`AnyCPU`.
