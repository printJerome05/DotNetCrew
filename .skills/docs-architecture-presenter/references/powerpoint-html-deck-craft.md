# Executive PowerPoint (`.pptx`), Interactive HTML Decks & Word Spec Craft

## 1. Audience-Aware Deck Blueprints

### Executive / Stakeholder Deck (6–8 Slides)
1. **Cover Slide:** System Name, Date, Business Purpose, Runtime Summary.
2. **Executive Snapshot:** 4–6 KPI cards (Projects, APIs, UI Screens, Entities, Deploy Targets) + 3 business takeaways.
3. **System Context & Value Flow:** High-level C4 Context diagram (who uses what, which external systems connect).
4. **Architecture & Technology Stack:** Layers, C#/VB.NET mix, `.NET Framework` vs modern `.NET` posture.
5. **Security, Compliance & Reliability Posture:** Auth model, data protection, health probes, CI/CD quality gates.
6. **Risks, Technical Debt & Modernization Roadmap:** Prioritized Q1/Q2/Q3 actions with effort vs. impact.

### Engineering Deep-Dive Deck (8–12 Slides)
Add after slide 4:
- **Solution & Project Dependency Graph** (generated from `Extract-DotNetSystemMap.ps1`)
- **API & Background Worker Inventory** (routes, auth policies, async queues)
- **Desktop / Web UI Navigation Map** (WinForms MVP / WPF MVVM / Blazor render modes)
- **Database Schema & Data Access Strategy** (EF Core writes, Dapper/ADO.NET reads, migration workflow)
- **Deployment Topology & Rollback Strategy** (handoff to `deployment-infra-agent`)

## 2. Slide Craft Rules
- **5x5 Rule:** Aim for <= 5–6 concise bullets per slide; move detailed tables to `ARCHITECTURE.md`.
- **16:9 Widescreen Canvas:** Always use `13.333 x 7.5 in` (`Build-ArchitectureDeck.py` default).
- **High Contrast & Legibility:** >= 14pt body text, >= 26pt slide titles, generous margins (`>= 0.7 in`).
- **Dual Output Guarantee:** Always emit both `architecture-deck.pptx` (when `python-pptx` is available) and `presentation.html` (zero-dependency interactive HTML with keyboard navigation and `@media print` PDF export).

## 3. Formal Word Handover Docs (`.docx`)
When stakeholders request a formal Word document, write the canonical Markdown handbook (`ARCHITECTURE.md`) first so it stays Git-diffable, then convert via `pandoc ARCHITECTURE.md -o ARCHITECTURE.docx` or `python-docx` so documentation never diverges from code.
