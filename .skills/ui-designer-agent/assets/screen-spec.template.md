# Screen & Component Specification (`<Screen Name>`)

> Store active copies in `../scratch/<feature>-spec.md` and mirror key contract paths into `../../_shared/blackboard/03-contracts.md`.

## 1. Screen Identity & Token Source
- **Screen / Route / Form:** `<e.g., FrmReceivingQueue.cs | Pages/Receiving/Index.razor>`
- **Token Source:** `<path to tokens.json>`
- **Generated Theme Artifacts:** `<tokens.css | ThemeTokens.Light.xaml | AppTheme.cs | AppMudTheme.cs>`
- **Prototype Canvas:** `<path to scratch/<feature>-canvas.html>`

## 2. Layout Geometry & Breakpoints / DPI Rules
- **Desktop Window Chrome:** Min size `1024x680`; `PerMonitorV2` safe at `100% / 125% / 150% / 200%`; primary layout via `Grid` / `TableLayoutPanel` (`8px` sibling gap, `12px` section gutter, `16px–24px` outer padding).
- **Web Responsive Breakpoints:**
  - `>= 1280px` (`Desktop`): Expanded nav rail (`240px`) + full columns + `420px` right slide-over drawer.
  - `768px–1279px` (`Tablet`): Collapsed icon rail (`48px`) + secondary columns tucked into drawer.
  - `<= 767px` (`Mobile`): Top header + off-canvas nav drawer + full-width stacked summary rows (zero horizontal body scroll).

## 3. Cross-Framework Component Mapping
| Slot | Semantic Role | WinForms | WPF / WinUI / Avalonia / MAUI | Blazor / MVC / Razor / Web Forms | Automation / Test Hook |
| :--- | :--- | :--- | :--- | :--- | :--- |
| Primary CTA | `<e.g., Create order>` | `Button` (`AcceptButton`) | `Button` (`AccentButtonStyle`) | `FluentButton` / `<button class="btn-primary">` | `create-order-btn` |
| Filter Search | `<e.g., Filter by PO #>` | `TextBox` + `Label` | `TextBox` (`PlaceholderText`) | `FluentSearch` / `<input type="search">` | `order-search-input` |
| Main Grid | `<e.g., Orders table>` | `DataGridView` (`DoubleBuffered`) | `DataGrid` / `CollectionView` | `FluentDataGrid` / `<table>` | `orders-grid` |
| Detail Drawer | `<e.g., Order inspector>` | `SplitContainer.Panel2` | `SplitView` / right `Grid` | `FluentDialog Panel` / `<dialog>` | `order-detail-drawer` |
| Validation | `<e.g., Inline errors>` | `ErrorProvider` + status `Panel` | `InfoBar` + field error | `FluentMessageBar` / `role="alert"` | `validation-summary` |

## 4. Mandatory 5-State Matrix
| State | Visual Presentation | Copy (Active Voice, Sentence Case) | Focus / Accessibility Behavior |
| :--- | :--- | :--- | :--- |
| **Populated** | Aligned columns, `tabular-nums` currency/IDs, status badge (icon + label) | Domain-real labels | Logical `TabIndex`; arrow keys inside grid |
| **Loading** | Layout-stable skeleton rows / indeterminate bar | `"Loading purchase orders..."` | `aria-busy="true"`; keep navigation usable |
| **Empty (Zero Data)** | Quiet centered message + single primary CTA | `"No purchase orders yet"` + `"Create purchase order"` | CTA receives clear tab focus |
| **Empty (Filter)** | Inline table empty state + reset link | `"No orders match the current filters"` + `"Clear filters"` | Clearing returns focus to search box |
| **Validation / Error** | Semantic danger banner + field-level message | `"Due date must be on or after the invoice date"` | Announce via `role="alert"` / `InfoBar`; do not trap focus |
| **Submitting / Busy** | Disabled primary CTA preserving width + inline spinner | `"Saving purchase order..."` | Prevent duplicate submit; cancel on close |

## 5. Keyboard Flow & Shortcut Map
- **Tab Order:** `1. Skip/Nav` -> `2. Search` -> `3. Status Filter` -> `4. Primary CTA` -> `5. Grid` -> `6. Drawer Fields` -> `7. Drawer Save / Cancel`
- **Shortcuts / Mnemonics:**
  - `Ctrl+K` / `/`: Focus search input
  - `Ctrl+N`: Trigger primary create action
  - `Ctrl+S` / `Enter` (`AcceptButton`): Save active form/drawer
  - `Escape` (`CancelButton`): Close drawer or cancel edit and restore focus to triggering element
  - `Alt+S` / `Alt+C`: Desktop mnemonic accelerators (`&Save`, `&Cancel`)

## 6. Heuristic & Conformance Sign-Off
- **Nielsen 10 Heuristics Audit:** `<Summary of checks; confirm 0 Severity 3-4 issues>`
- **WCAG 2.2 AA Contrast (`Test-DesignConformance.ps1`):** `<PASS — all body pairs >= 4.5:1, UI strokes >= 3:1>`
- **Handoff Target Pod:** `<winforms-desktop-agent | web-frontend-agent | direct XAML implementation>`
