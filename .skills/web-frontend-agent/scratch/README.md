# `web-frontend-agent/scratch/` — Isolated Web UI Prototyping Sandbox

This directory is the private visual and markup workbench for **Pod 05 (`web-frontend-agent`)**. Never create temporary `.html` mockups or experimental `.css` files inside the user's `Views/`, `Components/`, or `wwwroot/` folders—stage them here first.

---

## When to Prototype Here First

1. **Multi-Pane & Responsive Layouts:** Admin dashboards, split master-detail views, sticky-column financial grids, and slide-over drawers (`<dialog>`).
2. **Design Token & Contrast Verification:** Testing `:root` CSS custom properties, typography hierarchy, `tabular-nums` column alignment, and dark/light surface contrast (`>= 4.5:1`).
3. **Complete 5-State Modeling:** Wiring interactive state toggles (`Populated`, `Loading Skeleton`, `Empty`, `Validation Error`, `Submitting`) in a single self-contained HTML file before splitting into Razor Partials, ViewComponents, or Blazor components.

---

## Step-by-Step Sandbox Workflow

1. **Copy the Starter Template:**
   Copy [`../assets/ui-prototype-starter.html`](../assets/ui-prototype-starter.html) to `./scratch/<feature-name>-prototype.html` (for example, `./scratch/vendor-onboarding-prototype.html`).
2. **Iterate on Markup & Breakpoints:**
   Refine semantic HTML (`<main>`, `<section>`, `<table>`, `<dialog>`, `<label for="...">`) and verify responsive behavior at:
   - `1440px` (Desktop operational layout)
   - `768px` (Tablet / split-screen dock)
   - `390px` (Mobile viewport—zero unintended horizontal body scroll)
3. **Run Static Security & Accessibility Checks on Your Prototype:**
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File "..\scripts\Test-RazorAndWebAssets.ps1" -Path ".\vendor-onboarding-prototype.html"
   ```
4. **Port to Production Razor / Blazor:**
   Translate the validated HTML/CSS cleanly into `.cshtml` + `.cshtml.css` or `.razor` + `.razor.css`, replacing static form tags and inputs with Tag Helpers (`asp-controller`, `asp-action`, `asp-for`) or Blazor `<EditForm>` bindings.
5. **Housekeeping:**
   Remove obsolete one-off scratch files once the production view is verified, keeping only active task mockups.
