# `winforms-desktop-agent` Private Scratchpad

Use this directory for temporary desktop UI planning artifacts before editing production `*.Designer.*` or `*.xaml` files:
- `TableLayoutPanel` / `FlowLayoutPanel` row & column sizing grids and High-DPI wireframes
- Keyboard `TabIndex` and shortcut-key matrices (`AcceptButton`, `CancelButton`, mnemonics)
- Passive View `IView` + `Presenter` interface drafts when decomposing legacy "God Forms"
- XAML `DataTemplate` and `ResourceDictionary` structure sketches

**Hygiene Rule:** Keep temporary drafts strictly inside `./scratch/` and never leave scratch files in application folders.
