<#
.SYNOPSIS
    Generates Mermaid Architecture Diagrams (.md) and Editable Draw.io XML (.drawio) from system-map.json.
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .skills/docs-architecture-presenter/scripts/New-ArchitectureDiagrams.ps1 -MapPath ".skills/docs-architecture-presenter/scratch/system-map.json" -OutDir ".skills/docs-architecture-presenter/scratch/diagrams"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$MapPath,

    [Parameter(Mandatory = $true)]
    [string]$OutDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $MapPath -PathType Leaf)) {
    throw "System map JSON not found: $MapPath"
}

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$map = Get-Content -LiteralPath $MapPath -Raw -Encoding UTF8 | ConvertFrom-Json

function Sanitize-Id([string]$Name) {
    $id = ($Name -replace '[^A-Za-z0-9_]', '_')
    if ($id -match '^[0-9]') { $id = "N_$id" }
    return $id
}

function Escape-Xml([string]$Text) {
    return [System.Security.SecurityElement]::Escape($Text)
}

# --- 1. Build Mermaid Diagrams Markdown ---
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("# $($map.systemName) — System Architecture Diagrams")
[void]$sb.AppendLine("")
[void]$sb.AppendLine("Generated deterministically from `system-map.json` ($($map.metrics.projectCount) projects, $($map.metrics.endpointCount) endpoints, $($map.metrics.uiScreenCount) UI screens, $($map.metrics.entityCount) entities).")
[void]$sb.AppendLine("")

# 1A. Project Dependency Flowchart
[void]$sb.AppendLine("## 1. Solution & Project Dependency Map")
[void]$sb.AppendLine("")
[void]$sb.AppendLine('```mermaid')
[void]$sb.AppendLine("flowchart TD")
foreach ($p in @($map.projects)) {
    $id = Sanitize-Id $p.name
    $tfmStr = if (@($p.targetFrameworks).Count -gt 0) { (@($p.targetFrameworks) -join ', ') } else { 'unknown-tfm' }
    $label = "$($p.name) [$($p.language) | $($p.kind) | $tfmStr]"
    [void]$sb.AppendLine("    $id[`"$label`"]")
}
foreach ($p in @($map.projects)) {
    $srcId = Sanitize-Id $p.name
    foreach ($r in @($p.projectReferences)) {
        $dstId = Sanitize-Id $r
        [void]$sb.AppendLine("    $srcId --> $dstId")
    }
}
if (@($map.projects).Count -eq 0) {
    [void]$sb.AppendLine('    Empty["No .csproj or .vbproj files detected"]')
}
[void]$sb.AppendLine('```')
[void]$sb.AppendLine("")

# 1B. Runtime Request & Layer Flow (Sequence Diagram)
[void]$sb.AppendLine("## 2. End-to-End Request & Layer Flow")
[void]$sb.AppendLine("")
[void]$sb.AppendLine('```mermaid')
[void]$sb.AppendLine("sequenceDiagram")
[void]$sb.AppendLine("    actor User as End User")
if ($map.metrics.uiScreenCount -gt 0) {
    [void]$sb.AppendLine("    participant UI as Desktop / Web UI ($($map.metrics.uiScreenCount) views)")
}
if ($map.metrics.endpointCount -gt 0) {
    [void]$sb.AppendLine("    participant API as Backend API ($($map.metrics.endpointCount) routes)")
}
if ($map.metrics.dbContextCount -gt 0 -or $map.metrics.sqlFileCount -gt 0) {
    [void]$sb.AppendLine("    participant DB as Relational Database ($($map.metrics.entityCount) entities)")
}
if ($map.metrics.uiScreenCount -gt 0 -and $map.metrics.endpointCount -gt 0) {
    [void]$sb.AppendLine("    User->>UI: Interact with screen")
    [void]$sb.AppendLine("    UI->>API: Send validated DTO request")
    if ($map.metrics.dbContextCount -gt 0 -or $map.metrics.sqlFileCount -gt 0) {
        [void]$sb.AppendLine("    API->>DB: Execute parameterized query / transaction")
        [void]$sb.AppendLine("    DB-->>API: Return projected records")
    }
    [void]$sb.AppendLine("    API-->>UI: Return JSON / ProblemDetails")
    [void]$sb.AppendLine("    UI-->>User: Render updated view")
} elseif ($map.metrics.endpointCount -gt 0) {
    [void]$sb.AppendLine("    User->>API: Call HTTP endpoint")
    if ($map.metrics.dbContextCount -gt 0 -or $map.metrics.sqlFileCount -gt 0) {
        [void]$sb.AppendLine("    API->>DB: Query / Persist state")
        [void]$sb.AppendLine("    DB-->>API: Result set")
    }
    [void]$sb.AppendLine("    API-->>User: HTTP Response")
} else {
    [void]$sb.AppendLine("    User->>UI: Launch application workflow")
    if ($map.metrics.dbContextCount -gt 0 -or $map.metrics.sqlFileCount -gt 0) {
        [void]$sb.AppendLine("    UI->>DB: Execute data operation")
        [void]$sb.AppendLine("    DB-->>UI: Return dataset")
    }
    [void]$sb.AppendLine("    UI-->>User: Display result")
}
[void]$sb.AppendLine('```')
[void]$sb.AppendLine("")

# 1C. Data Model ERD (when DbContexts/Entities exist)
if (@($map.dbContexts).Count -gt 0 -or @($map.entities).Count -gt 0) {
    [void]$sb.AppendLine("## 3. Data Context & Entity Map")
    [void]$sb.AppendLine("")
    [void]$sb.AppendLine('```mermaid')
    [void]$sb.AppendLine("erDiagram")
    foreach ($ctx in @($map.dbContexts)) {
        $ctxId = Sanitize-Id $ctx.name
        foreach ($ent in @($ctx.entities)) {
            $entId = Sanitize-Id $ent
            [void]$sb.AppendLine("    $ctxId ||--o{ $entId : manages")
        }
    }
    [void]$sb.AppendLine('```')
    [void]$sb.AppendLine("")
}

$mermaidOut = Join-Path $OutDir "architecture-diagrams.md"
Set-Content -LiteralPath $mermaidOut -Value $sb.ToString() -Encoding UTF8

# --- 2. Build Editable Draw.io (.drawio) XML ---
$cells = New-Object System.Text.StringBuilder
[void]$cells.AppendLine('        <mxCell id="0" />')
[void]$cells.AppendLine('        <mxCell id="1" parent="0" />')

$nodeIds = @{}
$cellCounter = 2
$x = 60
$y = 60
$col = 0
foreach ($p in @($map.projects)) {
    $cid = "node_$cellCounter"
    $cellCounter++
    $nodeIds[$p.name] = $cid
    $fill = switch ($p.kind) {
        'WebOrApi'        { '#dae8fc' }
        'WinForms'        { '#d5e8d4' }
        'WPF'             { '#d5e8d4' }
        'TestProject'     { '#fff2cc' }
        default           { '#f5f5f5' }
    }
    $stroke = switch ($p.kind) {
        'WebOrApi'        { '#6c8ebf' }
        'WinForms'        { '#82b366' }
        'WPF'             { '#82b366' }
        'TestProject'     { '#d6b656' }
        default           { '#666666' }
    }
    $tfm = if (@($p.targetFrameworks).Count -gt 0) { (@($p.targetFrameworks) -join ', ') } else { '' }
    $label = Escape-Xml "$($p.name)`n($($p.language) - $($p.kind))`n$tfm"
    [void]$cells.AppendLine("        <mxCell id=`"$cid`" value=`"$label`" style=`"rounded=1;whiteSpace=wrap;html=1;fillColor=$fill;strokeColor=$stroke;fontStyle=1;`" vertex=`"1`" parent=`"1`">")
    [void]$cells.AppendLine("          <mxGeometry x=`"$x`" y=`"$y`" width=`"220`" height=`"80`" as=`"geometry`" />")
    [void]$cells.AppendLine("        </mxCell>")
    $col++
    if ($col -ge 3) {
        $col = 0
        $x = 60
        $y += 140
    } else {
        $x += 270
    }
}

foreach ($p in @($map.projects)) {
    if (-not $nodeIds.ContainsKey($p.name)) { continue }
    $src = $nodeIds[$p.name]
    foreach ($r in @($p.projectReferences)) {
        if (-not $nodeIds.ContainsKey($r)) { continue }
        $dst = $nodeIds[$r]
        $eid = "edge_$cellCounter"
        $cellCounter++
        [void]$cells.AppendLine("        <mxCell id=`"$eid`" edge=`"1`" parent=`"1`" source=`"$src`" target=`"$dst`" style=`"edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;endArrow=classic;`">")
        [void]$cells.AppendLine("          <mxGeometry relative=`"1`" as=`"geometry`" />")
        [void]$cells.AppendLine("        </mxCell>")
    }
}

$sysTitle = Escape-Xml $map.systemName
$drawioXml = @"
<mxfile host="DotNetCrew" modified="$($map.extractedAt)" version="2.1.0">
  <diagram id="dotnet-arch-map" name="$sysTitle Architecture">
    <mxGraphModel dx="1200" dy="800" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1169" pageHeight="827">
      <root>
$($cells.ToString().TrimEnd())
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>
"@

$drawioOut = Join-Path $OutDir "architecture-map.drawio"
Set-Content -LiteralPath $drawioOut -Value $drawioXml -Encoding UTF8

Write-Host "[OK] Diagrams generated: $mermaidOut and $drawioOut"
exit 0
