# Distilled Rules — `qa-testing-agent`

Curated high-signal .NET testing & TDD rules across C# and VB.NET. Hard budget: **<= 120 lines**.

- **Deterministic Time & Randomness:** Inject `TimeProvider` (with `FakeTimeProvider` in tests) instead of calling `DateTime.Now` / `DateTime.UtcNow` directly so billing cutoffs, token expiry, and schedules never flake across midnight or timezones.
- **No Fake-DB Over-Mocking:** Never use EF Core `InMemory` provider to assert SQL joins, unique constraints, raw SQL, or transaction rollbacks—use `Testcontainers` (SQL Server/Postgres) or real SQLite in-memory connections for relational verification.
- **VB.NET Test Parity:** In VB.NET xUnit/MSTest suites, enforce `Option Strict On`, mark async tests as `Public Async Function ...() As Task` (never `Async Sub`), and use `<Fact>` / `<Theory>` attributes cleanly.
- **Headless WinForms Testing:** Test WinForms business & validation flows by mocking Passive-View `IView` interfaces against the Presenter without instantiating visible HWND message loops; reserve `FlaUI` for thin end-to-end smoke checks.
- **Characterization First for Legacy Code:** Before refactoring untestable legacy VB.NET modules or God Forms, write Golden-Master characterization tests capturing current inputs/outputs to lock down existing behavior.
- **Accessible Playwright Locators:** Prefer `GetByRole`, `GetByLabel`, and `GetByTestId` over brittle CSS class chains, and wait for Blazor interactivity/network readiness instead of `Task.Delay` sleeps.
- **Test Isolation:** Reset database state cleanly between integration tests (`Respawn` or per-test rolled-back transaction/unique schema) so tests can execute in parallel in any order.
- **Assert Behavior, Not Implementation:** Verify observable outputs, persisted rows, HTTP status + `ProblemDetails` contracts, and UI states rather than asserting brittle internal mock call counts.
