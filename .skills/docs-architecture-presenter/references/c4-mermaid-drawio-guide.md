# C4 Modeling, Mermaid Flowcharts & Draw.io Guide for .NET Systems

## 1. C4 Diagram Levels Mapped to C# & VB.NET
1. **Level 1 — System Context:** Shows end users (Warehouse Clerks, Admins, Customers), the `.NET` application boundary, and external systems (SQL Server, ERP, SMTP, Payment Gateways, Identity Provider).
2. **Level 2 — Containers:** Maps deployable units: WinForms/WPF Desktop EXE, ASP.NET Core Web API, Blazor/Razor Web App, Windows Service/Worker, Relational DB, Redis Cache.
3. **Level 3 — Components:** Maps internal `.csproj`/`.vbproj` assemblies, Controllers/Minimal APIs, Presenters/ViewModels, EF Core `DbContext` + Dapper read services, and background queues.
4. **Level 4 — Code / Flows:** Sequence diagrams for critical transactions (e.g., Invoice Posting, Auth Token Refresh) and ERDs for relational tables.

## 2. Mermaid Safety & Readability Rules
- Always use supported diagram types: `flowchart TD/LR`, `sequenceDiagram`, `stateDiagram-v2`, `classDiagram`, `erDiagram`, `xychart-beta`.
- **Quote labels with special characters:** Use `api["Orders.Api (net9.0)"]` instead of unquoted parentheses or brackets.
- **Avoid HTML tags** (`<br/>`, `<b>`) inside Mermaid node text when rendering across Markdown viewers that enforce strict sanitization.
- Keep each diagram focused on **8–15 nodes**; split giant monoliths into one Overview diagram + per-subsystem detail diagrams.

## 3. Editable Draw.io (`.drawio`) Best Practices
- Use `New-ArchitectureDiagrams.ps1` to generate valid `<mxfile><diagram><mxGraphModel>` XML from `system-map.json`.
- Color-code containers consistently:
  - **Web / API:** Blue (`#dae8fc` / `#6c8ebf`)
  - **Desktop UI (WinForms / WPF):** Green (`#d5e8d4` / `#82b366`)
  - **Tests:** Amber (`#fff2cc` / `#d6b656`)
  - **Shared / Class Libraries:** Neutral (`#f5f5f5` / `#666666`)
- Always validate generated `.drawio` files as well-formed XML (`[xml](Get-Content ...)`) before delivery.
