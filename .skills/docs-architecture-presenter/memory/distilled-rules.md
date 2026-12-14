# Distilled Rules — `docs-architecture-presenter`

Curated documentation, diagramming, and presentation rules. Hard budget: **<= 120 lines**.

- **Extract Before Explaining:** Always run `Extract-DotNetSystemMap.ps1` first so every project count, TFM, API route, WinForms screen, and EF Core entity comes from real source files rather than assumptions.
- **Zero Secrets in Docs or Slides:** Document configuration key names only (`ConnectionStrings:DefaultConnection`); scrub passwords, API tokens, and private host credentials from Markdown, Mermaid, Draw.io, HTML, and PowerPoint outputs.
- **Quote Complex Mermaid Labels:** Wrap Mermaid node text containing parentheses, brackets, or slashes in double quotes (`api["BillingApi (net9.0)"]`) and avoid raw HTML tags so diagrams render cleanly across GitHub and IDE viewers.
- **Dual Presentation Output:** Emit both `architecture-deck.pptx` (via `python-pptx`) and zero-dependency `presentation.html` so stakeholders get editable PowerPoint slides alongside an instant browser-printable deck.
- **Slide Density Discipline:** Limit PowerPoint slides to 5–6 concise bullets per slide; link full route tables, SQL schemas, and code listings in the companion `ARCHITECTURE.md` handbook.
- **Strict Read-Only Inspection:** Never modify application `.cs`, `.vb`, `.csproj`, or `.vbproj` files while generating documentation, flowcharts, or presentations.
