[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Path = ".",

    [Parameter(Mandatory = $false)]
    [switch]$FailOnFindings
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-LineNumberAtOffset {
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Content,

        [Parameter(Mandatory = $true)]
        [int]$Index
    )

    if ($Index -le 0 -or [string]::IsNullOrEmpty($Content)) {
        return 1
    }

    $bounded = [Math]::Min($Index, $Content.Length)
    $prefix = $Content.Substring(0, $bounded)
    return ([regex]::Matches($prefix, "`n").Count + 1)
}

function Get-CompactSnippet {
    param(
        [Parameter(Mandatory = $true)]
        [string]$RawText
    )

    $collapsed = ($RawText -replace "\s+", " ").Trim()
    if ($collapsed.Length -gt 140) {
        return ($collapsed.Substring(0, 137) + "...")
    }
    return $collapsed
}

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target path does not exist: $Path"
}

$resolvedItem = Get-Item -LiteralPath $Path
$allowedExtensions = @(".cshtml", ".vbhtml", ".razor", ".html")
$targetFiles = New-Object System.Collections.Generic.List[System.IO.FileInfo]

if ($resolvedItem -is [System.IO.FileInfo]) {
    if ($allowedExtensions -contains $resolvedItem.Extension.ToLowerInvariant()) {
        $targetFiles.Add($resolvedItem)
    }
}
else {
    $discovered = Get-ChildItem -LiteralPath $resolvedItem.FullName -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object {
            ($allowedExtensions -contains $_.Extension.ToLowerInvariant()) -and
            ($_.FullName -notmatch '[\\/](bin|obj|node_modules|\.git|\.vs)[\\/]')
        }
    foreach ($f in $discovered) {
        $targetFiles.Add($f)
    }
}

$findings = New-Object System.Collections.Generic.List[object]

$ruleCounts = [ordered]@{
    HtmlRawXssRisk               = 0
    MissingAntiForgeryOnPostForm = 0
    InlineEventHandlerSmell      = 0
    InputMissingLabelAssociation = 0
    ImgMissingAltAttribute       = 0
}

$severityCounts = [ordered]@{
    High   = 0
    Medium = 0
    Low    = 0
}

function Add-Finding {
    param(
        [string]$FilePath,
        [int]$Line,
        [string]$RuleId,
        [string]$Rule,
        [string]$Severity,
        [string]$Snippet,
        [string]$Recommendation
    )

    $findings.Add([pscustomobject][ordered]@{
        file           = $FilePath
        line           = $Line
        ruleId         = $RuleId
        rule           = $Rule
        severity       = $Severity
        snippet        = (Get-CompactSnippet -RawText $Snippet)
        recommendation = $Recommendation
    })

    if ($ruleCounts.Contains($Rule)) {
        $ruleCounts[$Rule] = [int]$ruleCounts[$Rule] + 1
    }
    if ($severityCounts.Contains($Severity)) {
        $severityCounts[$Severity] = [int]$severityCounts[$Severity] + 1
    }
}

$rawHtmlRegex = [regex]::new('(@Html\.Raw\s*\(|new\s+MarkupString\s*\(|\(\s*MarkupString\s*\))', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
$formBlockRegex = [regex]::new('(?is)<form\b([^>]*)>(.*?)</form>')
$inlineHandlerRegex = [regex]::new('(?i)(?<![@\w-])on(click|submit|change|keyup|keydown|keypress|mouseover|mouseout|focus|blur|load|error)\s*=\s*["''][^"'']*["'']')
$imgTagRegex = [regex]::new('(?is)<img\b[^>]*>')
$inputTagRegex = [regex]::new('(?is)<input\b[^>]*>')
$labelWrapRegex = [regex]::new('(?is)<label\b[^>]*>.*?</label>')
$labelTagRegex = [regex]::new('(?is)<label\b[^>]*>')

foreach ($file in $targetFiles) {
    $content = [System.IO.File]::ReadAllText($file.FullName)
    if ([string]::IsNullOrWhiteSpace($content)) {
        continue
    }

    # 1. @Html.Raw / MarkupString XSS sinks
    foreach ($m in $rawHtmlRegex.Matches($content)) {
        $lineNum = Get-LineNumberAtOffset -Content $content -Index $m.Index
        $lineStart = $content.LastIndexOf("`n", [Math]::Max(0, $m.Index - 1)) + 1
        $lineEnd = $content.IndexOf("`n", $m.Index)
        if ($lineEnd -lt 0) { $lineEnd = $content.Length }
        $lineText = $content.Substring($lineStart, $lineEnd - $lineStart)

        Add-Finding `
            -FilePath $file.FullName `
            -Line $lineNum `
            -RuleId "WEB001" `
            -Rule "HtmlRawXssRisk" `
            -Severity "High" `
            -Snippet $lineText `
            -Recommendation "Avoid unencoded @Html.Raw or MarkupString on untrusted values; rely on automatic Razor encoding or sanitize HTML with an allowlist sanitizer."
    }

    # 2. <form method="post"> missing antiforgery protection
    foreach ($fm in $formBlockRegex.Matches($content)) {
        $openAttrs = $fm.Groups[1].Value
        $innerBody = $fm.Groups[2].Value

        $isPost = $openAttrs -match '(?i)\bmethod\s*=\s*["'']?post["'']?\b'
        if (-not $isPost) {
            continue
        }

        $explicitDisabled = $openAttrs -match '(?i)\basp-antiforgery\s*=\s*["'']?false["'']?\b'
        $hasTagHelperCsrf = ($openAttrs -match '(?i)\basp-(action|controller|page|route|antiforgery)\s*=') -and (-not $explicitDisabled)
        $hasExplicitToken = $innerBody -match '(?i)(@Html\.AntiForgeryToken\s*\(|<AntiforgeryToken\b|name\s*=\s*["'']__RequestVerificationToken["''])'

        if ($explicitDisabled -or ((-not $hasTagHelperCsrf) -and (-not $hasExplicitToken))) {
            $lineNum = Get-LineNumberAtOffset -Content $content -Index $fm.Index
            $openTagSnippet = "<form" + $openAttrs + ">"
            Add-Finding `
                -FilePath $file.FullName `
                -Line $lineNum `
                -RuleId "WEB002" `
                -Rule "MissingAntiForgeryOnPostForm" `
                -Severity "High" `
                -Snippet $openTagSnippet `
                -Recommendation "Protect mutating POST forms using Tag Helpers (asp-controller/asp-action), @Html.AntiForgeryToken(), or Blazor <AntiforgeryToken />."
        }
    }

    # 3. Inline DOM event handler smells (excluding Blazor @onclick/@onchange)
    foreach ($im in $inlineHandlerRegex.Matches($content)) {
        $lineNum = Get-LineNumberAtOffset -Content $content -Index $im.Index
        Add-Finding `
            -FilePath $file.FullName `
            -Line $lineNum `
            -RuleId "WEB003" `
            -Rule "InlineEventHandlerSmell" `
            -Severity "Medium" `
            -Snippet $im.Value `
            -Recommendation "Replace inline DOM event attributes (onclick=, onsubmit=) with unobtrusive JS modules, HTMX/Alpine attributes, or Blazor @onclick bindings to preserve CSP safety."
    }

    # 4. <input> missing programmatic <label> or ARIA label association
    $wrappedRanges = New-Object System.Collections.Generic.List[object]
    foreach ($lw in $labelWrapRegex.Matches($content)) {
        $wrappedRanges.Add([pscustomobject]@{
            Start = $lw.Index
            End   = $lw.Index + $lw.Length
        })
    }

    $knownLabelFors = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    $knownLabelAspFors = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

    foreach ($lt in $labelTagRegex.Matches($content)) {
        $tagVal = $lt.Value
        $forMatch = [regex]::Match($tagVal, '(?i)\bfor\s*=\s*["'']([^"'']+)["'']')
        if ($forMatch.Success) {
            [void]$knownLabelFors.Add($forMatch.Groups[1].Value.Trim())
        }
        $aspForMatch = [regex]::Match($tagVal, '(?i)\basp-for\s*=\s*["'']([^"'']+)["'']')
        if ($aspForMatch.Success) {
            [void]$knownLabelAspFors.Add($aspForMatch.Groups[1].Value.Trim())
        }
    }

    foreach ($inp in $inputTagRegex.Matches($content)) {
        $inpText = $inp.Value

        # Skip non-labelable input types and hidden Tag Helper inputs
        if ($inpText -match '(?i)\btype\s*=\s*["'']?(hidden|submit|button|reset|image)["'']?\b') {
            continue
        }

        $isWrappedInLabel = $false
        foreach ($rng in $wrappedRanges) {
            if ($inp.Index -ge $rng.Start -and $inp.Index -le $rng.End) {
                $isWrappedInLabel = $true
                break
            }
        }
        if ($isWrappedInLabel) {
            continue
        }

        if ($inpText -match '(?i)\baria-(label|labelledby)\s*=\s*["''][^"'']+["'']') {
            continue
        }

        $idMatch = [regex]::Match($inpText, '(?i)\bid\s*=\s*["'']([^"'']+)["'']')
        if ($idMatch.Success -and $knownLabelFors.Contains($idMatch.Groups[1].Value.Trim())) {
            continue
        }

        $aspForInputMatch = [regex]::Match($inpText, '(?i)\basp-for\s*=\s*["'']([^"'']+)["'']')
        if ($aspForInputMatch.Success -and $knownLabelAspFors.Contains($aspForInputMatch.Groups[1].Value.Trim())) {
            continue
        }

        $lineNum = Get-LineNumberAtOffset -Content $content -Index $inp.Index
        Add-Finding `
            -FilePath $file.FullName `
            -Line $lineNum `
            -RuleId "WEB004" `
            -Rule "InputMissingLabelAssociation" `
            -Severity "Medium" `
            -Snippet $inpText `
            -Recommendation "Associate every visible <input> with a <label for='...'>, <label asp-for='...'>, wrapping <label>, or explicit aria-label."
    }

    # 5. <img> missing alt attribute
    foreach ($img in $imgTagRegex.Matches($content)) {
        $imgText = $img.Value
        if ($imgText -notmatch '(?i)\balt\s*=') {
            $lineNum = Get-LineNumberAtOffset -Content $content -Index $img.Index
            Add-Finding `
                -FilePath $file.FullName `
                -Line $lineNum `
                -RuleId "WEB005" `
                -Rule "ImgMissingAltAttribute" `
                -Severity "Medium" `
                -Snippet $imgText `
                -Recommendation "Provide a descriptive alt='...' attribute on <img> tags, or alt='' for purely decorative graphics."
            }
    }
}

$result = [pscustomobject][ordered]@{
    scannedPath      = $resolvedItem.FullName
    filesScanned     = $targetFiles.Count
    totalFindings    = $findings.Count
    countsBySeverity = [pscustomobject]$severityCounts
    countsByRule     = [pscustomobject]$ruleCounts
    findings         = @($findings.ToArray())
}

$jsonOutput = $result | ConvertTo-Json -Depth 6
Write-Output $jsonOutput

if ($FailOnFindings -and $findings.Count -gt 0) {
    exit 1
}
exit 0
