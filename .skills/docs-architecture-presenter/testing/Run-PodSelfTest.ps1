<#
.SYNOPSIS
    Deterministic self-test for Pod 15 (docs-architecture-presenter).
    Verifies Extract-DotNetSystemMap.ps1, New-ArchitectureDiagrams.ps1, and Build-ArchitectureDeck.py
    against a realistic temporary mixed C# Web API + VB.NET WinForms + EF Core fixture solution.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$podRoot   = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$extractor = Join-Path $podRoot "scripts\Extract-DotNetSystemMap.ps1"
$diagramer = Join-Path $podRoot "scripts\New-ArchitectureDiagrams.ps1"
$deckPy    = Join-Path $podRoot "scripts\Build-ArchitectureDeck.py"

$tmpRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("dotnetcrew-docs-test-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$srcDir  = Join-Path $tmpRoot "SampleErp"
$outDir  = Join-Path $tmpRoot "out"

try {
    New-Item -ItemType Directory -Path (Join-Path $srcDir "Erp.Api"), (Join-Path $srcDir "Erp.Desktop"), (Join-Path $srcDir "Erp.Data"), $outDir -Force | Out-Null

    Set-Content -LiteralPath (Join-Path $srcDir "SampleErp.sln") -Value "Microsoft Visual Studio Solution File, Format Version 12.00" -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Data\Erp.Data.csproj") -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="Microsoft.EntityFrameworkCore" Version="9.0.0" /></ItemGroup>
</Project>
'@ -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Data\ErpDbContext.cs") -Value @'
using Microsoft.EntityFrameworkCore;
public class ErpDbContext : DbContext {
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<Customer> Customers { get; set; }
}
'@ -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Api\Erp.Api.csproj") -Value @'
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
  <ItemGroup><ProjectReference Include="..\Erp.Data\Erp.Data.csproj" /></ItemGroup>
</Project>
'@ -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Api\OrdersController.cs") -Value @'
[Route("api/orders")]
public class OrdersController : ControllerBase {
    [HttpGet("{id}")]
    public IActionResult GetOrder(int id) => Ok();
    [HttpPost]
    public IActionResult CreateOrder() => Ok();
}
'@ -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Api\appsettings.json") -Value '{ "ConnectionStrings": { "DefaultConnection": "PLACEHOLDER_NOT_EXPORTED" }, "Features": { "Audit": true } }' -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Desktop\Erp.Desktop.vbproj") -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net9.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="..\Erp.Data\Erp.Data.csproj" /></ItemGroup>
</Project>
'@ -Encoding UTF8

    Set-Content -LiteralPath (Join-Path $srcDir "Erp.Desktop\FrmInvoice.vb") -Value @'
Public Class FrmInvoice
    Inherits System.Windows.Forms.Form
End Class
'@ -Encoding UTF8

    # 1. Extract System Map
    $mapPath = Join-Path $outDir "system-map.json"
    & powershell -NoProfile -ExecutionPolicy Bypass -File $extractor -Path $srcDir -OutFile $mapPath | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $mapPath)) { throw "Extract-DotNetSystemMap.ps1 failed" }

    $mapRaw = Get-Content -LiteralPath $mapPath -Raw -Encoding UTF8
    if ($mapRaw -match 'PLACEHOLDER_NOT_EXPORTED') { throw "Secret value leaked into system-map.json!" }

    $map = $mapRaw | ConvertFrom-Json
    if ($map.metrics.projectCount -ne 3)  { throw "Expected 3 projects, got $($map.metrics.projectCount)" }
    if ($map.metrics.endpointCount -ne 2) { throw "Expected 2 endpoints, got $($map.metrics.endpointCount)" }
    if ($map.metrics.uiScreenCount -ne 1) { throw "Expected 1 UI screen, got $($map.metrics.uiScreenCount)" }
    if ($map.metrics.entityCount -ne 2)   { throw "Expected 2 entities, got $($map.metrics.entityCount)" }

    # 2. Generate Mermaid + Draw.io XML
    & powershell -NoProfile -ExecutionPolicy Bypass -File $diagramer -MapPath $mapPath -OutDir $outDir | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "New-ArchitectureDiagrams.ps1 failed" }

    $mermaidFile = Join-Path $outDir "architecture-diagrams.md"
    $drawioFile  = Join-Path $outDir "architecture-map.drawio"
    if (-not (Test-Path -LiteralPath $mermaidFile) -or -not (Test-Path -LiteralPath $drawioFile)) {
        throw "Diagram outputs missing"
    }
    $mermaidText = Get-Content -LiteralPath $mermaidFile -Raw -Encoding UTF8
    if ($mermaidText -notmatch 'flowchart TD' -or $mermaidText -notmatch 'erDiagram') {
        throw "Mermaid diagram missing expected flowchart/erDiagram blocks"
    }
    [xml]$drawioXml = Get-Content -LiteralPath $drawioFile -Raw -Encoding UTF8
    if (-not $drawioXml.mxfile.diagram.mxGraphModel) { throw "Invalid Draw.io XML structure" }

    # 3. Generate HTML + PPTX Presentation Deck
    $env:PYTHONUTF8 = "1"
    $deckOut = & python $deckPy --map $mapPath --out-dir $outDir --title "SampleErp Architecture" | Out-String
    if ($LASTEXITCODE -ne 0) { throw "Build-ArchitectureDeck.py failed: $deckOut" }
    $deckJson = $deckOut | ConvertFrom-Json
    if (-not (Test-Path -LiteralPath (Join-Path $outDir "presentation.html"))) {
        throw "presentation.html not generated"
    }
    if ($deckJson.pptxGenerated -and -not (Test-Path -LiteralPath (Join-Path $outDir "architecture-deck.pptx"))) {
        throw "architecture-deck.pptx reported generated but file missing"
    }

    Write-Host "[PASS] docs-architecture-presenter self-test passed (Projects=3, Endpoints=2, Screens=1, Entities=2, DrawIO=validXML, Slides=$($deckJson.slideCount), PPTX=$($deckJson.pptxGenerated))."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tmpRoot) {
        Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
