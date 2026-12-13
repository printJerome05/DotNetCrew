<#
.SYNOPSIS
    Read-Only Design System & WCAG Contrast Conformance Scanner (PowerShell 5.1+).
.DESCRIPTION
    Deterministically audits design tokens and UI view files (.xaml, .axaml, .css, .razor, .cshtml, .aspx,
    and *.Designer.*) without modifying any file:
      1. ContrastRatioFailure : Validates WCAG 2.1/2.2 contrast ratios across all theme modes in tokens.json.
      2. RawHexColorBypass    : Flags hardcoded hex colors inside UI views/stylesheets bypassing semantic tokens.
      3. OffGridSpacingOrRadius : Flags spacing/padding/margin/radius pixel values off the 4px Fluent grid.
      4. OffRampFontSize      : Flags font sizes outside the Fluent 2 typography ramp.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Path,

    [Parameter()]
    [string]$TokensPath = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target path not found: $Path"
}

$resolvedPath = (Resolve-Path -LiteralPath $Path).Path
$excludeRegex = '\\(\.git|bin|obj|node_modules|packages)\\'

$filesToScan = @()
if (Test-Path -LiteralPath $resolvedPath -PathType Leaf) {
    $filesToScan = @(Get-Item -LiteralPath $resolvedPath)
} else {
    $allowedExt = @('.json', '.xaml', '.axaml', '.css', '.razor', '.cshtml', '.aspx', '.cs', '.vb')
    $filesToScan = @(Get-ChildItem -LiteralPath $resolvedPath -Recurse -File | Where-Object {
        $_.FullName -notmatch $excludeRegex -and ($allowedExt -contains $_.Extension.ToLowerInvariant())
    })
}

if ($TokensPath -and (Test-Path -LiteralPath $TokensPath)) {
    $tokItem = Get-Item -LiteralPath $TokensPath
    if (-not ($filesToScan | Where-Object { $_.FullName -ieq $tokItem.FullName })) {
        $filesToScan += $tokItem
    }
}

$findings = @()
$contrastChecks = @()

$countsByRule = [ordered]@{
    ContrastRatioFailure   = 0
    RawHexColorBypass      = 0
    OffGridSpacingOrRadius = 0
    OffRampFontSize        = 0
}

function Add-Finding {
    param(
        [string]$Rule,
        [string]$Severity,
        [string]$File,
        [int]$Line,
        [string]$Message
    )
    $script:countsByRule[$Rule] = $script:countsByRule[$Rule] + 1
    $script:findings += [PSCustomObject]@{
        rule     = $Rule
        severity = $Severity
        file     = $File
        line     = $Line
        message  = $Message
    }
}

function Get-RelativeLuminance {
    param([string]$Hex)
    $clean = $Hex.Trim().TrimStart('#')
    if ($clean.Length -eq 8) { $clean = $clean.Substring(2) }
    if ($clean.Length -ne 6) { return $null }

    $channels = @(
        ([Convert]::ToInt32($clean.Substring(0, 2), 16) / 255.0),
        ([Convert]::ToInt32($clean.Substring(2, 2), 16) / 255.0),
        ([Convert]::ToInt32($clean.Substring(4, 2), 16) / 255.0)
    )
    $lin = @()
    foreach ($c in $channels) {
        if ($c -le 0.03928) {
            $lin += ($c / 12.92)
        } else {
            $lin += [Math]::Pow((($c + 0.055) / 1.055), 2.4)
        }
    }
    return (0.2126 * $lin[0]) + (0.7152 * $lin[1]) + (0.0722 * $lin[2])
}

function Get-ContrastRatio {
    param([string]$Hex1, [string]$Hex2)
    $l1 = Get-RelativeLuminance $Hex1
    $l2 = Get-RelativeLuminance $Hex2
    if ($null -eq $l1 -or $null -eq $l2) { return $null }
    $hi = [Math]::Max($l1, $l2)
    $lo = [Math]::Min($l1, $l2)
    return [Math]::Round((($hi + 0.05) / ($lo + 0.05)), 2)
}

$allowedOpticalPx = @(0, 1, 2, 6, 10, 9999)
$allowedFontRamp = @(12, 13, 14, 16, 18, 20, 24, 28, 32, 40, 68)
$scannedCount = 0

foreach ($file in $filesToScan) {
    $ext = $file.Extension.ToLowerInvariant()
    $name = $file.Name

    # Only scan .cs/.vb if they are Designer files (read-only audit for hardcoded colors)
    if (($ext -eq '.cs' -or $ext -eq '.vb') -and $name -notmatch '\.Designer\.(cs|vb)$') {
        continue
    }

    # 1. JSON Token Contrast Audit
    if ($ext -eq '.json') {
        if ($name -notmatch 'tokens') { continue }
        $rawJson = Get-Content -LiteralPath $file.FullName -Raw
        $tokObj = $null
        try { $tokObj = $rawJson | ConvertFrom-Json } catch { continue }
        if ($null -eq $tokObj.PSObject.Properties['themes'] -or $null -eq $tokObj.PSObject.Properties['contrastPairs']) {
            continue
        }
        $scannedCount++
        foreach ($themeProp in $tokObj.themes.PSObject.Properties) {
            $themeName = $themeProp.Name
            $themeMap = $themeProp.Value
            foreach ($pair in $tokObj.contrastPairs) {
                $fgProp = $themeMap.PSObject.Properties[$pair.foreground]
                $bgProp = $themeMap.PSObject.Properties[$pair.background]
                if ($null -eq $fgProp -or $null -eq $bgProp) { continue }
                $fgHex = [string]$fgProp.Value.'$value'
                $bgHex = [string]$bgProp.Value.'$value'
                $ratio = Get-ContrastRatio $fgHex $bgHex
                $minRatio = [double]$pair.minRatio
                $passed = ($null -ne $ratio -and $ratio -ge $minRatio)
                $contrastChecks += [PSCustomObject]@{
                    file       = $file.FullName
                    theme      = $themeName
                    label      = $pair.label
                    foreground = "$($pair.foreground) ($fgHex)"
                    background = "$($pair.background) ($bgHex)"
                    ratio      = $ratio
                    minRatio   = $minRatio
                    passed     = $passed
                }
                if (-not $passed) {
                    Add-Finding -Rule 'ContrastRatioFailure' -Severity 'High' -File $file.FullName -Line 1 `
                        -Message "Theme '$themeName' pair '$($pair.label)' ($fgHex on $bgHex) has contrast ${ratio}:1, below required ${minRatio}:1."
                }
            }
        }
        continue
    }

    # Skip token definition files for raw hex checks (they ARE the token source)
    $isTokenDefinitionFile = ($name -match '(?i)(tokens\.css|ThemeTokens.*\.x?aml|Colors\.xaml)$')
    $scannedCount++
    $lines = Get-Content -LiteralPath $file.FullName

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $lineNum = $i + 1
        $line = $lines[$i]
        $trimmed = $line.Trim()

        # Skip comment lines
        if ($trimmed -match '^(//|/\*|\*|<!--|''|@\*)') { continue }

        # 2. Raw Hex Color Bypass
        if (-not $isTokenDefinitionFile) {
            # Allow CSS custom property declarations like --color-bg: #FFFFFF;
            $isCssVarDecl = ($ext -eq '.css' -and $trimmed -match '^--[a-z0-9-]+\s*:')
            if (-not $isCssVarDecl) {
                if ($ext -in @('.xaml', '.axaml')) {
                    if ($line -match '(?i)\b(Background|Foreground|BorderBrush|Stroke|Fill|TextColor|BackgroundColor)\s*=\s*"#[0-9A-Fa-f]{3,8}"') {
                        Add-Finding -Rule 'RawHexColorBypass' -Severity 'Medium' -File $file.FullName -Line $lineNum `
                            -Message "Hardcoded hex color in XAML attribute ($($Matches[0])). Reference a semantic ThemeResource/DynamicResource/AppThemeBinding token instead."
                    }
                } elseif ($ext -in @('.css', '.razor', '.cshtml', '.aspx')) {
                    if ($line -match '(?i)(color|background|background-color|border-color|fill|stroke)\s*:\s*#[0-9A-Fa-f]{3,8}\b') {
                        Add-Finding -Rule 'RawHexColorBypass' -Severity 'Medium' -File $file.FullName -Line $lineNum `
                            -Message "Hardcoded hex color ($($Matches[0])). Use a semantic CSS custom property var(--color-...) from tokens.css."
                    }
                } elseif ($name -match '\.Designer\.(cs|vb)$') {
                    if ($line -match 'Color\.FromArgb\s*\(') {
                        Add-Finding -Rule 'RawHexColorBypass' -Severity 'Low' -File $file.FullName -Line $lineNum `
                            -Message "Hardcoded Color.FromArgb inside Designer file. Move runtime palette styling to AppTheme.Apply() after InitializeComponent()."
                    }
                }
            }
        }

        # 3. Off-Grid Spacing / Radius (CSS & XAML)
        if ($ext -eq '.css' -and -not $isTokenDefinitionFile) {
            foreach ($m in [regex]::Matches($line, '(?i)\b(margin|padding|gap|row-gap|column-gap|border-radius)\s*:\s*([^;]+);')) {
                $propVal = $m.Groups[2].Value
                foreach ($pxm in [regex]::Matches($propVal, '\b([0-9]+)px\b')) {
                    $px = [int]$pxm.Groups[1].Value
                    if (($px % 4 -ne 0) -and ($allowedOpticalPx -notcontains $px)) {
                        Add-Finding -Rule 'OffGridSpacingOrRadius' -Severity 'Low' -File $file.FullName -Line $lineNum `
                            -Message "Value '${px}px' on '$($m.Groups[1].Value)' is off the 4px Fluent spacing/radius grid."
                    }
                }
            }
        } elseif ($ext -in @('.xaml', '.axaml') -and -not $isTokenDefinitionFile) {
            foreach ($m in [regex]::Matches($line, '(?i)\b(Margin|Padding|Spacing|CornerRadius)\s*=\s*"([0-9,\s]+)"')) {
                $nums = $m.Groups[2].Value -split '[,\s]+' | Where-Object { $_ -match '^[0-9]+$' }
                foreach ($n in $nums) {
                    $px = [int]$n
                    if (($px % 4 -ne 0) -and ($allowedOpticalPx -notcontains $px)) {
                        Add-Finding -Rule 'OffGridSpacingOrRadius' -Severity 'Low' -File $file.FullName -Line $lineNum `
                            -Message "Value '$px' on '$($m.Groups[1].Value)' is off the 4px Fluent spacing/radius grid."
                    }
                }
            }
        }

        # 4. Off-Ramp Font Size
        if ($ext -eq '.css' -and -not $isTokenDefinitionFile) {
            foreach ($m in [regex]::Matches($line, '(?i)\bfont-size\s*:\s*([0-9]+)px\b')) {
                $sz = [int]$m.Groups[1].Value
                if ($allowedFontRamp -notcontains $sz) {
                    Add-Finding -Rule 'OffRampFontSize' -Severity 'Low' -File $file.FullName -Line $lineNum `
                        -Message "Font size '${sz}px' is outside the Fluent 2 type ramp ($($allowedFontRamp -join ', '))."
                }
            }
        } elseif ($ext -in @('.xaml', '.axaml') -and -not $isTokenDefinitionFile) {
            foreach ($m in [regex]::Matches($line, '(?i)\bFontSize\s*=\s*"([0-9]+)"')) {
                $sz = [int]$m.Groups[1].Value
                if ($allowedFontRamp -notcontains $sz) {
                    Add-Finding -Rule 'OffRampFontSize' -Severity 'Low' -File $file.FullName -Line $lineNum `
                        -Message "FontSize '$sz' is outside the Fluent 2 type ramp ($($allowedFontRamp -join ', '))."
                }
            }
        }
    }
}

[PSCustomObject]@{
    scannedPath    = $resolvedPath
    filesScanned   = $scannedCount
    totalFindings  = $findings.Count
    countsByRule   = $countsByRule
    contrastPassed = (@($contrastChecks | Where-Object { $_.passed }).Count)
    contrastTotal  = $contrastChecks.Count
    findings       = $findings
} | ConvertTo-Json -Depth 6
