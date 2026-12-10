# ADR-[NNNN]: [Short Imperative Decision Title]

- **Status:** Proposed | Accepted | Superseded by ADR-[XXXX]
- **Date:** YYYY-MM-DD
- **Deciders:** `dotnet-orchestrator` + User
- **Affected Projects & TFMs:** `[ProjectA (net8.0), LegacyClient (net48, VB.NET)]`

---

## 1. Context & Problem Statement

Describe the architectural driver, domain constraints, existing `.sln`/TFM realities (from `Inspect-DotNetSolution.ps1`), team language mix (`C#` / `VB.NET`), and why a decision is needed now.

## 2. Decision Drivers & Invariants

- **Runtime & Language Compatibility:** (e.g., Must remain `CLSCompliant` across `net48` VB.NET WinForms and `net8.0` C# Web API)
- **Data Integrity & Concurrency:** (e.g., Optimistic concurrency via `RowVersion`; zero-downtime SQL schema evolution)
- **Operational Simplicity:** (e.g., Deployable to existing Windows Server IIS farm without introducing distributed message brokers)

## 3. Considered Options

| Option | Summary | Pros | Cons / Risks |
| :--- | :--- | :--- | :--- |
| **Option A (Chosen)** | [Pattern / Technology] | [Concrete benefit] | [Known trade-off & mitigation] |
| **Option B** | [Alternative 1] | [Concrete benefit] | [Why rejected for this context] |
| **Option C** | [Alternative 2] | [Concrete benefit] | [Why rejected for this context] |

## 4. Decision Outcome

State the chosen architecture clearly and list the concrete structural rules enforced across pods:
- **Layer / Module Boundaries:** ...
- **Shared Contract Location:** ...
- **Data Access Pattern:** ...
- **UI Decoupling Pattern:** ...

## 5. Verification & Fitness Functions

- **Build & Test Gate:** `[Invoke-DotNetQualityGate.ps1 / Run-PodSelfTest.ps1]`
- **Static / Security Checks:** `[Test-VbNetStrictCompliance.ps1 / Test-WinFormsDesignerSafety.ps1 / security-auditor-agent]`
