[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$podRoot = Split-Path -Parent $PSScriptRoot
$converterScript = Join-Path $podRoot "scripts\Convert-DesignTokens.ps1"
$scannerScript = Join-Path $podRoot "scripts\Test-DesignConformance.ps1"
$starterTokens = Join-Path $podRoot "assets\tokens.template.json"
$starterCanvas = Join-Path $podRoot "assets\design-canvas.html"
$tempDir = Join-Path $podRoot ("scratch\_selftest_" + [guid]::NewGuid().ToString("N"))

foreach ($req in @($converterScript, $scannerScript, $starterTokens, $starterCanvas)) {
    if (-not (Test-Path -LiteralPath $req)) {
        throw "Required pod file missing: $req"
    }
}

New-Item -ItemType Directory -Path $tempDir -Force | Out-Null
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

try {
    # 1. Verify starter tokens.template.json passes 100% of WCAG contrast pairs across Light, Dark, and High Contrast
    $starterTokReport = (& $scannerScript -Path $starterTokens) | ConvertFrom-Json
    if ($starterTokReport.totalFindings -ne 0) {
        throw "Starter tokens.template.json failed conformance: $($starterTokReport | ConvertTo-Json -Compress)"
    }
    if ($starterTokReport.contrastTotal -lt 30 -or $starterTokReport.contrastPassed -ne $starterTokReport.contrastTotal) {
        throw "Expected >= 30 passing contrast checks on starter tokens, got $($starterTokReport.contrastPassed)/$($starterTokReport.contrastTotal)"
    }

    # 2. Verify Convert-DesignTokens.ps1 generates all 8 target artifacts cleanly & every XAML/AXAML parses as valid XML
    $genDir = Join-Path $tempDir "generated"
    $genReport = (& $converterScript -TokensPath $starterTokens -OutputDir $genDir -Targets all) | ConvertFrom-Json
    if ($genReport.fileCount -ne 9) {
        throw "Expected 9 generated files across all targets (css + 2 wpf + winui + maui + avalonia + winforms-cs + winforms-vb + mudblazor), got $($genReport.fileCount)"
    }
    foreach ($f in $genReport.files) {
        if (-not (Test-Path -LiteralPath $f.path)) {
            throw "Generated file missing: $($f.path)"
        }
        $ext = [System.IO.Path]::GetExtension($f.path).ToLowerInvariant()
        if ($ext -in @('.xaml', '.axaml')) {
            $xml = New-Object System.Xml.XmlDocument
            $xml.Load($f.path)
        }
    }

    # Verify generated token files produce 0 conformance findings
    $genScanReport = (& $scannerScript -Path $genDir) | ConvertFrom-Json
    if ($genScanReport.totalFindings -ne 0) {
        throw "Expected 0 conformance findings on generated token artifacts, got $($genScanReport.totalFindings): $($genScanReport | ConvertTo-Json -Compress)"
    }

    # 3. Bad fixture tests (should trigger all 4 conformance rule classes)
    $badDir = Join-Path $tempDir "bad"
    New-Item -ItemType Directory -Path $badDir -Force | Out-Null

    $badTokensPath = Join-Path $badDir "bad-tokens.json"
    $badTokensJson = @'
{
  "themes": {
    "light": {
      "fg": { "$value": "#999999", "$type": "color" },
      "bg": { "$value": "#FFFFFF", "$type": "color" }
    }
  },
  "contrastPairs": [
    { "foreground": "fg", "background": "bg", "minRatio": 4.5, "label": "Low contrast test" }
  ]
}
'@
    [System.IO.File]::WriteAllText($badTokensPath, $badTokensJson, $utf8NoBom)

    $badXamlPath = Join-Path $badDir "BadOrderView.xaml"
    $badXaml = @'
<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
    <Border Background="#123456" Padding="13">
        <TextBlock Text="Order Total" FontSize="17" />
    </Border>
</UserControl>
'@
    [System.IO.File]::WriteAllText($badXamlPath, $badXaml, $utf8NoBom)

    $badCssPath = Join-Path $badDir "bad-page.css"
    $badCss = @'
.order-card {
  color: #333333;
  padding: 15px;
  font-size: 19px;
}
'@
    [System.IO.File]::WriteAllText($badCssPath, $badCss, $utf8NoBom)

    $badReport = (& $scannerScript -Path $badDir) | ConvertFrom-Json
    if ($badReport.countsByRule.ContrastRatioFailure -ne 1) {
        throw "Expected ContrastRatioFailure=1, got $($badReport.countsByRule.ContrastRatioFailure)"
    }
    if ($badReport.countsByRule.RawHexColorBypass -lt 2) {
        throw "Expected RawHexColorBypass>=2, got $($badReport.countsByRule.RawHexColorBypass)"
    }
    if ($badReport.countsByRule.OffGridSpacingOrRadius -lt 2) {
        throw "Expected OffGridSpacingOrRadius>=2, got $($badReport.countsByRule.OffGridSpacingOrRadius)"
    }
    if ($badReport.countsByRule.OffRampFontSize -lt 2) {
        throw "Expected OffRampFontSize>=2, got $($badReport.countsByRule.OffRampFontSize)"
    }

    # 4. Clean view fixtures (should trigger 0 findings)
    $goodDir = Join-Path $tempDir "good"
    New-Item -ItemType Directory -Path $goodDir -Force | Out-Null

    $goodXamlPath = Join-Path $goodDir "GoodOrderView.xaml"
    $goodXaml = @'
<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
    <Border Background="{DynamicResource ColorNeutralBackground1Brush}" Padding="16" CornerRadius="8">
        <TextBlock Text="Order Total" Foreground="{DynamicResource ColorNeutralForeground1Brush}" FontSize="14" />
    </Border>
</UserControl>
'@
    [System.IO.File]::WriteAllText($goodXamlPath, $goodXaml, $utf8NoBom)

    $goodCssPath = Join-Path $goodDir "good-page.css"
    $goodCss = @'
.order-card {
  color: var(--color-neutral-foreground-1);
  background: var(--color-neutral-background-1);
  padding: 16px;
  border-radius: 8px;
  font-size: 14px;
}
'@
    [System.IO.File]::WriteAllText($goodCssPath, $goodCss, $utf8NoBom)

    $goodReport = (& $scannerScript -Path $goodDir) | ConvertFrom-Json
    if ($goodReport.totalFindings -ne 0) {
        throw "Expected 0 findings on clean fixtures, got $($goodReport.totalFindings): $($goodReport | ConvertTo-Json -Compress)"
    }

    Write-Output "PASS: ui-designer-agent self-test succeeded ($($starterTokReport.contrastPassed)/$($starterTokReport.contrastTotal) WCAG contrast checks passed, 9/9 token artifacts generated & XML-validated, 4/4 bad rule classes caught, 0 findings on clean fixtures)."
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit 0
