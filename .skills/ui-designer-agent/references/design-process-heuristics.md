# Design Process, Nielsen Heuristics, Copywriting & Anti-Slop Craft

> Reference for `ui-designer-agent`. Load when shaping a new screen, redesigning an existing desktop/web workflow, writing microcopy, or running a usability review before handoff.

---

## 1. End-to-End Design Workflow (Brief -> Handoff)

Work in two deliberate passes before any production UI code is written:

### Pass 1 — Structure & Domain Grounding
1. **Subject & Audience Grounding:** Identify the domain (warehouse POS, clinical intake, ledger reconciliation, fleet telemetry), primary operator persona, frequency of use (high-volume keyboard operator vs occasional browser visitor), and physical environment (1080p shop-floor kiosk, 4K 150% laptop, mobile field tablet).
2. **Information Architecture (IA):** Define primary navigation (3–7 top-level sections), secondary grouping, and escape paths before picking visual ornament.
3. **Low-Fi ASCII / Structural Wireframe:** Map header, command bar, primary workspace, detail pane/drawer, and footer/status bar. Annotate conditional flows (*"Click row -> opens 420px right slide-over drawer; Escape closes and returns focus to triggering row"*).
4. **Two-Pass Originality Critique:** Inspect your proposed layout, palette, and typography against the anti-slop checklist (Section 5). Revise anything that reads like a generic template before moving to Pass 2.

### Pass 2 — Visual System, States & Verification
1. **Token System:** Lock global primitives and semantic alias tokens in `tokens.json` (Light, Dark, High-Contrast) and verify WCAG contrast ratios (`>= 4.5:1` body, `>= 3:1` large/UI).
2. **Interactive Canvas Prototype:** Clone `../assets/design-canvas.html` into `../scratch/` with realistic domain copy (never `Lorem ipsum`, never `Item 1 / Item 2`). Test desktop chrome at `100% / 150% / 200%` DPI and web viewports at `1440px / 768px / 390px`.
3. **Complete the 5-State Matrix:** Specify exact visuals and copy for every state (Section 2).
4. **Heuristic & Accessibility Audit:** Score against Nielsen's 10 Usability Heuristics (Section 3), verify keyboard flow (`Tab`, `Shift+Tab`, `Enter`, `Escape`, `Ctrl+S`, `Alt` mnemonics), and run `Test-DesignConformance.ps1`.

---

## 2. Mandatory 5-State Component & Screen Matrix

Every data-driven desktop form, XAML page, Razor view, or Blazor component must explicitly design all five states:

| State | Visual & Interaction Design | Common Pitfall to Avoid |
| :--- | :--- | :--- |
| **1. Loading** | Layout-stable skeleton rows (Web/XAML) or subtle progress bar/ring (`ProgressRing` / `ProgressBar IsIndeterminate`) keeping headers and navigation interactive. Set `aria-busy="true"` on web. | Blocking the whole window with a modal spinner or shifting layout height violently when rows arrive. |
| **2. Empty** | Distinguish **Zero Data** (*"No purchase orders yet"* + primary CTA *"Create purchase order"*) from **Zero Filter Hits** (*"No orders match 'Pending + Warehouse B'"* + *"Clear filters"* action). | Rendering a blank white grid with no explanation or action. |
| **3. Populated** | Clear scan hierarchy: left-aligned text, right-aligned `tabular-nums` numerics/currency, status badges pairing color + icon/text (never color alone), quiet borders, deliberate column widths. | Wrapping every row in heavy drop-shadow cards or truncating primary identifiers without tooltip/detail access. |
| **4. Validation / Error** | Summary banner (`InfoBar Severity="Error"` / `role="alert"`) + inline field message (`ErrorProvider` / `asp-validation-for`) telling the user *what failed* and *how to fix it*. | Generic *"An error occurred"* toasts or modal `MessageBox.Show` popups on every field blur. |
| **5. Submitting / Busy** | Disable re-entrant primary button with explicit verb (*"Saving order..."*), preserve button width so layout does not jump, and support cancellation where safe (`CancellationToken`). | Allowing double-click duplicate POSTs/inserts or wiping unsaved user input on transient errors. |

---

## 3. Jakob Nielsen's 10 Usability Heuristics & Severity Scale

Source: Nielsen Norman Group — *10 Usability Heuristics for User Interface Design* (`https://www.nngroup.com/articles/ten-usability-heuristics/`).

Evaluate every screen spec and prototype against all 10 heuristics:

1. **Visibility of System Status:** Immediate feedback on save, sync, background jobs, unsaved dirty indicators (`*`), and active filters.
2. **Match Between System and Real World:** Domain vocabulary users actually speak (*"Void invoice"*, *"Receive stock"*)—never internal DB column names or jargon (`IsSoftDeleted`, `WebhookConfigId`).
3. **User Control and Freedom:** Clear `Cancel` (`Escape`), non-destructive `Undo` or confirmation on irreversible deletes, and never trapping keyboard focus in an invalid field (`AutoValidate.EnableAllowFocusChange` in WinForms).
4. **Consistency and Standards:** Same verb across button, dialog title, and confirmation toast (*"Archive"* button -> *"Archive 3 orders?"* -> *"3 orders archived"*); respect OS conventions (Windows `OK / Cancel` left-to-right; Web standard landmarks).
5. **Error Prevention:** Constrain inputs with pickers/masks, show formatting hints before submission, mark destructive buttons clearly, and guard irreversible actions with explicit confirmation.
6. **Recognition Rather Than Recall:** Keep active filter chips, column headers, keyboard shortcut hints (`Ctrl+S`), and contextual metadata visible instead of forcing users to remember codes across tabs.
7. **Flexibility and Efficiency of Use:** Provide keyboard shortcuts, `AcceptButton`/`CancelButton`, bulk actions, and compact density for power operators while keeping defaults obvious for new users.
8. **Aesthetic and Minimalist Design:** Remove decorative clutter, redundant borders, and low-value chrome so primary data and actions carry visual priority.
9. **Help Users Recognize, Diagnose, and Recover from Errors:** Plain-language, non-blaming error messages specifying the exact field/rule and recovery step (*"Due date must be on or after the invoice date (2026-12-13)."*).
10. **Help and Documentation:** Inline field helper text, contextual `TeachingTip`/tooltips, and searchable keyboard-shortcut overlays (`?` or `F1`) instead of 50-page external PDFs.

### Severity Rating Rubric (0–4)
- **0:** Not a usability problem.
- **1 (Cosmetic):** Fix only if extra time permits.
- **2 (Minor):** Low-priority polish item.
- **3 (Major):** Must fix before engineering handoff—causes repeated operator friction or errors.
- **4 (Catastrophe):** Hard blocker—prevents task completion, causes data loss, or fails accessibility.

---

## 4. UI Microcopy & Labeling Standards

- **Active, Specific Verbs:** Use *"Save vendor"*, *"Approve 4 claims"*, *"Export CSV"* — never vague *"Submit"*, *"Click here"*, or *"Yes"* on destructive dialogs.
- **Sentence Case by Default:** Use sentence case for headings, labels, navigation items, and buttons (*"Account settings"*, not `"ACCOUNT SETTINGS"` or `"Account Settings"`).
- **No Unnecessary Punctuation or Filler:** Omit trailing periods on labels and short toast messages; avoid apologetic error copy (*"Oops! Sorry, something went wrong"* -> *"Unable to reach the billing server. Your draft is saved locally—try again in a moment."*).
- **Consistent Vocabulary:** Name an entity one way across desktop forms, web pages, emails, and reports.

---

## 5. Anti-Slop Quality Bar (Avoiding Generic AI UI Tropes)

Audit every design against these common synthetic defaults and eliminate them unless the client's brief explicitly asks for them:
- **Card-Kit Soup:** Chopping all content into identical rounded cards with identical soft shadows (`rgba(0,0,0,0.1)`), regardless of visual hierarchy. Prefer flat surface layering (Canvas -> Subtle Container -> Elevated Overlay) and spacing rhythm.
- **Eyebrow & Meta Chrome Clutter:** Putting a tracked-out `ALL-CAPS` eyebrow above every title, `A · B · C` middle-dot strings everywhere, `WORD — fragment` headers, or appending `→` to every link/button.
- **Fake Numbered Markers:** Adding `01 / 02 / 03` badges to sections that are not a real sequence or stepper.
- **Decorative Gradient & Neon Overuse:** Flooding backgrounds with purple/cyan gradients or putting brand accent color on massive hero cards. Keep 85–90% of enterprise surfaces calm neutral tones; spend boldness in **one** intentional focal point.
- **Gratuitous Motion:** Fade-and-slide-up animations on every scroll section or bouncy hover scale on every table card. Use motion only to explain state changes (opening a drawer, expanding a group, confirming a save) and honor `prefers-reduced-motion` / Windows *Show animations* settings.

---

## 6. Developer Handoff Checklist

Before passing a screen spec to `winforms-desktop-agent`, `web-frontend-agent`, or implementing XAML directly:
- [ ] Single-source `tokens.json` validated (zero contrast failures; Light, Dark, and High-Contrast modes defined).
- [ ] Generated framework artifacts (`tokens.css`, `ThemeTokens.*.xaml`, `AppTheme.cs`/`.vb`, or `MudTheme`) smoke-checked.
- [ ] All 5 UI states documented with real domain copy.
- [ ] Cross-framework control mapping completed (no ambiguous "custom widget" placeholders).
- [ ] Keyboard tab order, shortcuts/mnemonics, and focus-return behavior annotated.
- [ ] Accessibility hooks specified (`AutomationProperties.AutomationId`, `AccessibleName`, `aria-label`, `data-testid`).
- [ ] Zero Nielsen Severity 3–4 issues remaining.
