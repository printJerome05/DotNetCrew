# Proven Patterns — `docs-architecture-presenter`

## End-to-End 3-Command Architecture Dossier Pipeline
```powershell
# 1. Extract ground-truth JSON map from any C# / VB.NET solution
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/docs-architecture-presenter/scripts/Extract-DotNetSystemMap.ps1" -Path "." -OutFile ".skills/docs-architecture-presenter/scratch/system-map.json"

# 2. Generate Mermaid diagrams + editable Draw.io XML
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/docs-architecture-presenter/scripts/New-ArchitectureDiagrams.ps1" -MapPath ".skills/docs-architecture-presenter/scratch/system-map.json" -OutDir "./docs/architecture"

# 3. Build PowerPoint (.pptx) + interactive HTML slide deck
python ".skills/docs-architecture-presenter/scripts/Build-ArchitectureDeck.py" --map ".skills/docs-architecture-presenter/scratch/system-map.json" --out-dir "./docs/architecture" --title "System Architecture"
```
