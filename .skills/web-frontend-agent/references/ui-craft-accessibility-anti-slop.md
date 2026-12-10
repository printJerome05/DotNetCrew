# UI Craft, Accessibility (`WCAG 2.2 AA`) & Anti-Slop Design Manual

## Table of Contents
1. [Intentional Enterprise UI vs. Generic AI Tropes](#1-intentional-enterprise-ui-vs-generic-ai-tropes)
2. [Design Tokens: Typography, Spacing Rhythm & Contrast](#2-design-tokens-typography-spacing-rhythm--contrast)
3. [The Mandatory 5-State Component Matrix](#3-the-mandatory-5-state-component-matrix)
4. [Enterprise Data Tables, Filters & Slide-Over Drawers](#4-enterprise-data-tables-filters--slide-over-drawers)
5. [WCAG 2.2 AA Keyboard & Screen-Reader Checklist](#5-wcag-22-aa-keyboard--screen-reader-checklist)
6. [Live Browser Subagent Verification Protocol](#6-live-browser-subagent-verification-protocol)

---

## 1. Intentional Enterprise UI vs. Generic AI Tropes

Business `.NET` applications—accounting ledgers, clinic schedulers, warehouse dispatchers, admin consoles—are used 6–8 hours a day by domain operators. Avoid unmistakable "AI-generated template" habits that hurt usability:

| Anti-Slop Smell (Avoid) | Intentional Craft Replacement (Prefer) |
| :--- | :--- |
| Gratuitous purple-to-cyan neon gradients on every header and button | Calm, high-contrast neutral surface hierarchy (`slate`/`zinc` surfaces) with **one** purposeful brand accent for primary actions |
| Four identical giant KPI cards with fake "+12.4% from last month" filler | Task-oriented summary strip showing real actionable counts (e.g., *Overdue Invoices (4)*, *Pending Approvals (2)*) that filter the grid when clicked |
| Excessive outer padding (`p-10`), huge rounded-3xl cards, tiny data viewport | Information-dense yet breathable spacing (`8px` / `12px` / `16px` / `24px` scale) keeping primary work tables above the fold |
| Mystery icon-only action buttons with no text or accessible label | Labeled primary button + clear secondary actions with `aria-label` and keyboard tooltips |
| Center-aligned multi-line paragraphs and center-aligned numeric columns | Left-aligned text labels, right-aligned monetary/quantity columns with `tabular-nums`, left/center status pills |
| Raw exception stack traces or silent blank screens on failure | Structured inline banner with human-readable recovery advice and reference `TraceId` |

> **Match Existing Host Design Systems First:** If the workspace already uses Bootstrap 5, MudBlazor, Fluent UI Blazor, Radzen, or a corporate Tailwind config, extend its existing CSS variables and component primitives faithfully instead of bolting on clashing visual styles.

---

## 2. Design Tokens: Typography, Spacing Rhythm & Contrast

Define CSS custom properties on `:root` (or map onto existing Bootstrap `--bs-*` / Tailwind theme variables) so colors and spacing stay consistent across Razor Views, Blazor CSS isolation, and prototypes in `./scratch/`:

```css
:root {
  /* Neutral Surface Hierarchy */
  --ui-bg-canvas: #f8fafc;
  --ui-bg-surface: #ffffff;
  --ui-bg-subtle: #f1f5f9;
  --ui-border-subtle: #e2e8f0;
  --ui-border-strong: #cbd5e1;

  /* Text Hierarchy (All meet >= 4.5:1 contrast on white/canvas) */
  --ui-text-primary: #0f172a;
  --ui-text-secondary: #475569;
  --ui-text-muted: #64748b;

  /* Semantic Actions & Statuses */
  --ui-accent: #1d4ed8;
  --ui-accent-hover: #1e40af;
  --ui-danger: #b91c1c;
  --ui-danger-bg: #fef2f2;
  --ui-success: #15803d;
  --ui-success-bg: #f0fdf4;
  --ui-warning: #b45309;
  --ui-warning-bg: #fffbeb;

  /* Focus Ring (WCAG 2.4.7 / 2.4.11 Focus Appearance) */
  --ui-focus-ring: 0 0 0 3px rgba(29, 78, 216, 0.35);

  /* Consistent Radius & Elevation */
  --ui-radius-sm: 0.375rem;
  --ui-radius-md: 0.5rem;
  --ui-shadow-sm: 0 1px 2px rgba(15, 23, 42, 0.06);
}
```

### Typography Rules for Data-Heavy `.NET` Screens
- **Tabular Figures:** Apply `font-variant-numeric: tabular-nums;` to every currency, quantity, timestamp, invoice ID, and percentage cell so decimal points align vertically down columns.
- **Readable Measure:** Constrain help prose, descriptions, and empty-state instructions to `55ch–70ch` max-width so lines remain effortless to scan.
- **Clear Type Scale:** Use at most 4–5 distinct font sizes per screen (Page Title `1.5rem/600`, Section Heading `1.125rem/600`, Body/Inputs `0.9375rem` or `0.875rem`, Table Header/Meta `0.75rem` uppercase with `0.04em` tracking).

---

## 3. The Mandatory 5-State Component Matrix

Before marking any Razor View or Blazor component done, verify all five operational states exist in markup:

1. **Loading / Streaming State:**
   - Render layout-matched skeleton rows (`aria-busy="true"`, `aria-live="polite"`) with fixed heights so content arrival causes zero Cumulative Layout Shift (`CLS`).
2. **Empty State (Zero Records vs. Zero Filter Matches):**
   - Distinguish *"No invoices created yet"* (show warm explanation + **Create First Invoice** primary button) from *"No invoices match filter `Status = Overdue`"* (show **Clear Filters** button).
3. **Populated State (Edge-Case Resilient):**
   - Handle 120-character customer names (`text-overflow: ellipsis` with `title` or wrapping), `$0.00` vs negative credit balances `($1,240.50)`, and missing optional fields (`—` em-dash muted placeholder, never literal `"null"` or `"01/01/0001"`!).
4. **Validation & Server Error State:**
   - Highlight invalid fields (`aria-invalid="true"`, `aria-describedby="field-error-id"`), show summary errors at the top of long forms with jump links, and preserve all user-entered text on POST roundtrips.
5. **Submitting / In-Flight Mutation State:**
   - Disable or guard the submit button during async submission (`disabled` or `aria-disabled="true"`), swap label/spinner without changing button width, and announce completion via toast/status banner (`role="status"`).

---

## 4. Enterprise Data Tables, Filters & Slide-Over Drawers

### Responsive Data Tables Without Losing Critical Columns
- Wrap wide tables in a horizontal scroll container (`overflow-x: auto; -webkit-overflow-scrolling: touch;`) with sticky header `thead th { position: sticky; top: 0; }` and sticky right-hand action column on mid-sized viewports, or provide a clean stacked summary card view below `640px`.
- Always use semantic `<table class="data-table">`, `<caption>` (can be `.visually-hidden`), `<th scope="col">`, and `aria-sort="ascending|descending|none"` on sortable column headers.
- Include explicit pagination context: *"Showing 21–40 of 318 purchase orders"* alongside page-size selector and keyboard-accessible Previous/Next links.

### Slide-Over Detail Drawers vs. Center Modals
- Reserve centered confirmation modals (`<dialog>`) for short, high-consequence confirmations (e.g., *Void Invoice #1048?* with explicit destructive verb button `"Void Invoice"`, never ambiguous `"OK"` / `"Yes"`).
- Prefer right-hand slide-over drawers (`480px–640px` max-width) for editing multi-field records while keeping the parent table context visible behind a subtle backdrop.

```html
<dialog id="invoice-drawer" class="ui-drawer" aria-labelledby="drawer-title">
  <form method="dialog" class="ui-drawer-header">
    <h2 id="drawer-title">Edit Invoice #INV-2048</h2>
    <button type="submit" class="btn-icon" aria-label="Close panel">&times;</button>
  </form>
  <div class="ui-drawer-body">
    <!-- Strongly-typed form fields or HTMX target container -->
  </div>
</dialog>
```

```css
.ui-drawer {
  margin: 0 0 0 auto;
  width: min(34rem, 100vw);
  height: 100dvh;
  max-height: 100dvh;
  border: 0;
  border-left: 1px solid var(--ui-border-subtle);
  background: var(--ui-bg-surface);
  padding: 0;
  box-shadow: -8px 0 24px rgba(15, 23, 42, 0.12);
}

.ui-drawer::backdrop {
  background: rgba(15, 23, 42, 0.35);
}

@media (prefers-reduced-motion: no-preference) {
  .ui-drawer[open] {
    animation: slide-in-right 160ms cubic-bezier(0.16, 1, 0.3, 1);
  }
}

@keyframes slide-in-right {
  from { transform: translateX(100%); }
  to { transform: translateX(0); }
}
```

### Playwright & Automated E2E Testability Readiness
Design markup so automated tests (`qa-testing-agent`) interact through user-visible semantics first:
- Ensure buttons have distinct accessible names when repeated across table rows (`aria-label="Approve invoice INV-2048"` rather than 20 identical `"Approve"` buttons with zero row context, or scope within `<tr>` rows).
- Add `data-testid="..."` only on composite custom widgets (date-range pickers, multi-select comboboxes, canvas charts) where ARIA roles alone are insufficient.

---

## 5. WCAG 2.2 AA Keyboard & Screen-Reader Checklist

- **Skip Navigation:** `_Layout.cshtml` / `MainLayout.razor` includes `<a class="skip-link" href="#main-content">Skip to main content</a>` targeting `<main id="main-content" tabindex="-1">`.
- **Programmatic Labels:** Every `<input>`, `<select>`, and `<textarea>` has a matching `<label for="...">` / `<label asp-for="...">` (placeholder text is **never** a substitute for a `<label>`!). Search inputs inside compact toolbars may use `<label class="visually-hidden" for="q">Search orders</label>`.
- **Visible Keyboard Focus:** Never write `outline: none` without immediately supplying a high-contrast `:focus-visible` ring (`box-shadow: var(--ui-focus-ring)`).
- **Native `<dialog>` Element:** Prefer standard HTML `<dialog>` (`dialog.showModal()`) for modals—it provides native top-layer rendering, background inertness, focus trapping, and `Escape` dismissal out of the box.
- **Status Badges Never Rely on Color Alone:** Pair color tint with explicit text + icon (`Paid`, `Overdue`, `Draft`) so red-green color-blind operators read statuses instantaneously.
- **Reduced Motion:** Wrap transitions/animations in `@media (prefers-reduced-motion: reduce)` fallbacks so skeleton shimmer and drawer slides become instant when requested by OS accessibility settings.

---

## 6. Live Browser Subagent Verification Protocol

Whenever the web application (or a standalone prototype served locally) can be inspected live, invoke the `browser` subagent with an explicit, verifiable completion checklist:

1. **Desktop Viewport (`1440 x 900`):** Verify visual hierarchy, column alignment, `tabular-nums` alignment on amounts, hover/focus states, and zero horizontal page overflow.
2. **Mobile / Tablet Viewport (`390 x 844` & `768 x 1024`):** Verify navigation collapse, form input tap targets (`>= 36px–44px` height), and table scroll/card responsiveness.
3. **Interactive Flow & Validation:** Submit an intentionally invalid form to verify field-level validation messages and preserved inputs; then submit valid data to verify PRG redirect / Blazor state update.
4. **Console & Network Cleanliness:** Confirm zero uncaught JavaScript console errors, zero `404` broken CSS/JS/font assets, and presence of `__RequestVerificationToken` on mutating forms.
