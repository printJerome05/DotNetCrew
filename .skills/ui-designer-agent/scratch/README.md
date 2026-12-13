# `ui-designer-agent/scratch/` — Isolated Design Studio & Prototyping Workbench

All temporary design briefs, ASCII wireframes, experimental `tokens.json` files, generated preview outputs, and interactive HTML canvas mockups live strictly inside this folder—never inside application `Views/`, `Forms/`, `Themes/`, or `wwwroot/` directories.

## Recommended Scratch Workflow
1. Copy `../assets/design-brief.template.md` -> `./<feature>-brief.md` to lock down domain context, audience, density, and target C#/.NET frameworks.
2. Copy `../assets/tokens.template.json` -> `./<feature>-tokens.json` and tune brand/surface/semantic tokens.
3. Run `../scripts/Convert-DesignTokens.ps1` to generate preview CSS, XAML `ResourceDictionary`, WinForms `AppTheme`, or `MudTheme` files into `./generated/`.
4. Copy `../assets/design-canvas.html` -> `./<feature>-canvas.html` and preview in Chrome across Windows 11 chrome (100%–200% DPI), Web viewports (1440 / 768 / 390), Light/Dark/High-Contrast themes, and all 5 UI states.
5. Copy `../assets/screen-spec.template.md` -> `./<feature>-spec.md` and run `../scripts/Test-DesignConformance.ps1` before handing off to `winforms-desktop-agent`, `web-frontend-agent`, or implementing XAML directly.
6. Clean up obsolete one-off scratch artifacts once production files are verified.
