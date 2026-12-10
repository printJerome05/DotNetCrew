# C# <-> VB.NET Mixed-Solution Interop Guide

Enterprise `.NET` solutions frequently combine VB.NET WinForms or domain libraries with modern C# ASP.NET Core APIs and shared libraries. Both languages compile to the same IL, but several language boundary traps require deliberate design.

---

## 1. The Golden Rule: CLS-Compliant Boundaries

Add `<Assembly: CLSCompliant(True)>` (VB) or `[assembly: CLSCompliant(true)]` (C#) to shared class libraries so the compiler catches cross-language incompatibilities immediately:

| Trap | Why It Breaks Cross-Language Callers | Safe Shared Boundary Design |
| :--- | :--- | :--- |
| **Case-only member differences** | C# allows `public int id;` and `public int Id { get; }`; VB.NET is case-insensitive and fails to resolve the ambiguous symbol (`BC30521`). | Use unique, PascalCase public member names; prefix private fields (`_id`) and never expose public fields. |
| **Unsigned integers (`uint`, `ulong`, `sbyte`)** | Not CLS-compliant; causes friction with legacy VB.NET code and COM/DataSet bindings. | Expose `int` (`Integer`), `long` (`Long`), `decimal` (`Decimal`) on public contracts. |
| **C# `record` with `init`-only properties** | VB.NET cannot use `with` expressions or set `init`-only properties in object initializers cleanly across older VB compilers. | Provide an explicit public constructor (positional record or standard class with `get; set;` DTOs) when VB.NET constructs the type. |
| **C# `ref struct` (`Span<T>`, `ReadOnlySpan<T>`)** | VB.NET cannot declare or consume `ref struct` parameters cleanly. | Keep `Span<T>` optimizations inside C# internals; expose `byte[]`, `string`, or `ReadOnlyMemory<T>` on public boundaries. |
| **Nullable Reference Types (`string?`)** | VB.NET ignores C# NRT compiler annotations and does not emit nullability warnings on reference types. | Always validate public method arguments with `ArgumentNullException.ThrowIfNull(...)` (modern .NET) or `If x Is Nothing Then Throw New ArgumentNullException(NameOf(x))` at C#/VB boundaries! |
| **Extension Methods** | C# uses `static class` + `this T`; VB.NET uses `Module` + `<Extension()>`. | Apply `[Extension]` / `<System.Runtime.CompilerServices.Extension()>` and keep extension classes `Public` in well-known namespaces so both languages see them seamlessly. |

---

## 2. Consuming C# Async, Tuples & Generics from VB.NET

- **ValueTuples:** Supported cleanly in modern VB.NET (`Dim result = Await service.GetTotalsAsync(ct)` -> `result.SubTotal`, `result.Tax`), provided `System.ValueTuple` is available on `.NET Framework 4.6.x` or built-in on `net472+` / modern `.NET`.
- **Optional & Named Parameters:** C# uses `Method(count: 5)`, VB.NET uses `Method(count:=5)`. Avoid changing default parameter values on a shared library without recompiling both C# and VB.NET callers (default values are baked into the call site IL!).
- **Indexed Properties:** VB.NET supports parameterized properties (`Public Property Item(key As String) As String`); C# only supports default indexers (`this[string key]`) and must call non-default VB indexed properties via `get_Item(key)` / `set_Item(key, val)`. Expose methods (`GetValue(key)`) instead of named indexed properties on shared APIs.

---

## 3. Translating VB.NET <-> C# Without Losing Semantics

When translating a module from VB.NET to C# (or vice versa), verify these 8 subtle semantic shifts:
1. **`Select Case` vs `switch`:** VB `Select Case` does **not** fall through implicitly and supports ranges (`Case 1 To 10`, `Case Is >= 100`). Map to C# `switch` relational patterns (`>= 1 and <= 10`).
2. **`For i = 0 To count`:** VB `For` loops are **inclusive** of the upper bound (`<= count`), whereas C# `for (int i = 0; i < count; i++)` is typically exclusive! Watch for off-by-one bugs (`For i = 0 To list.Count - 1`).
3. **`Mid(s, start, len)` vs `String.Substring`:** `Microsoft.VisualBasic.Strings.Mid` is **1-based** and tolerates lengths exceeding string end; `.Substring` is **0-based** and throws `ArgumentOutOfRangeException`.
4. **`Static` local variables in VB:** `Static counter As Integer` inside a VB `Sub`/`Function` persists across invocations (compiler emits a hidden field on the class!). Translate to a private instance/static field in C#.
5. **VB `Integer` Division & Bankers Rounding:** `CInt(2.5)` uses **Banker's Rounding (to even = 2)**; C# `(int)2.5` **truncates (= 2)**, while `CInt(3.5) = 4` vs `(int)3.5 = 3`! Use explicit `Math.Round(val, MidpointRounding.AwayFromZero)` or `MidpointRounding.ToEven` when translating financial code!
6. **VB `ReDim Preserve arr(n)`:** `Dim arr(5) As String` allocates **6 elements** (indices `0..5`), whereas `new string[5]` in C# allocates **5 elements** (`0..4`).
7. **VB `Using` / `TryCast` / `Handles`:** Remember `Handles` auto-subscribes inside the compiler-generated property setter of `WithEvents` fields; in C#, explicit `+=` wiring in `InitializeComponent()` or constructor must match.
8. **Namespace Root (`<RootNamespace>`):** VB.NET implicitly prefixes every `Namespace Foo` inside a `.vbproj` with `<RootNamespace>`, whereas C# treats `namespace Foo` as absolute! Double-check fully-qualified type names after converting a project.
