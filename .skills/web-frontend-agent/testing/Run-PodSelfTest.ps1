[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$podRoot = Split-Path -Parent $PSScriptRoot
$scannerScript = Join-Path $podRoot "scripts\Test-RazorAndWebAssets.ps1"
$starterAsset = Join-Path $podRoot "assets\ui-prototype-starter.html"
$tempDir = Join-Path $podRoot ("scratch\_selftest_" + [guid]::NewGuid().ToString("N"))

if (-not (Test-Path -LiteralPath $scannerScript)) {
    throw "Scanner script missing at: $scannerScript"
}
if (-not (Test-Path -LiteralPath $starterAsset)) {
    throw "Starter HTML asset missing at: $starterAsset"
}

New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

try {
    # 1. Vulnerable / inaccessible Razor view fixture (should trigger all 5 rules)
    $badRazorPath = Join-Path $tempDir "BadInvoiceEdit.cshtml"
    $badRazorContent = @'
@model InvoiceEditViewModel
<div class="banner">
    <img src="/images/company-banner.png" />
    <div>@Html.Raw(Model.UntrustedCustomerHtml)</div>
</div>

<form method="post" action="/Invoices/Update">
    <input type="text" name="InvoiceNumber" placeholder="Invoice #" />
    <button type="submit" onclick="submitFormNow()">Save</button>
</form>
'@
    [System.IO.File]::WriteAllText($badRazorPath, $badRazorContent, [System.Text.UTF8Encoding]::new($false))

    # 2. Clean MVC Razor view + clean Blazor component (should trigger ZERO findings)
    $goodRazorPath = Join-Path $tempDir "GoodInvoiceEdit.cshtml"
    $goodRazorContent = @'
@model InvoiceEditViewModel
<div class="banner">
    <img src="~/images/company-banner.png" alt="Northwind Billing Portal" asp-append-version="true" />
    <p>@Model.SafeSummary</p>
</div>

<form asp-controller="Invoices" asp-action="Update" method="post">
    <label asp-for="InvoiceNumber"></label>
    <input asp-for="InvoiceNumber" class="form-control" />
    <button type="submit" class="btn btn-primary">Save Invoice</button>
</form>
'@
    [System.IO.File]::WriteAllText($goodRazorPath, $goodRazorContent, [System.Text.UTF8Encoding]::new($false))

    $goodBlazorPath = Join-Path $tempDir "GoodCounterCard.razor"
    $goodBlazorContent = @'
<section aria-labelledby="counter-heading">
    <h2 id="counter-heading">Line Items</h2>
    <label for="qty-input">Quantity</label>
    <input id="qty-input" type="number" @bind="_quantity" />
    <button type="button" @onclick="Increment">Add Item</button>
</section>

@code {
    private int _quantity = 1;
    private void Increment() => _quantity++;
}
'@
    [System.IO.File]::WriteAllText($goodBlazorPath, $goodBlazorContent, [System.Text.UTF8Encoding]::new($false))

    # Assert BadInvoiceEdit.cshtml triggers all 5 rules
    $badJson = & $scannerScript -Path $badRazorPath
    $badReport = $badJson | ConvertFrom-Json

    if ($badReport.filesScanned -ne 1) {
        throw "Expected filesScanned=1 for bad fixture, got $($badReport.filesScanned)"
    }
    if ($badReport.countsByRule.HtmlRawXssRisk -ne 1) {
        throw "Expected HtmlRawXssRisk=1, got $($badReport.countsByRule.HtmlRawXssRisk)"
    }
    if ($badReport.countsByRule.MissingAntiForgeryOnPostForm -ne 1) {
        throw "Expected MissingAntiForgeryOnPostForm=1, got $($badReport.countsByRule.MissingAntiForgeryOnPostForm)"
    }
    if ($badReport.countsByRule.InlineEventHandlerSmell -ne 1) {
        throw "Expected InlineEventHandlerSmell=1, got $($badReport.countsByRule.InlineEventHandlerSmell)"
    }
    if ($badReport.countsByRule.InputMissingLabelAssociation -ne 1) {
        throw "Expected InputMissingLabelAssociation=1, got $($badReport.countsByRule.InputMissingLabelAssociation)"
    }
    if ($badReport.countsByRule.ImgMissingAltAttribute -ne 1) {
        throw "Expected ImgMissingAltAttribute=1, got $($badReport.countsByRule.ImgMissingAltAttribute)"
    }

    # Assert clean Razor + Blazor files + starter HTML asset produce 0 findings
    $goodRazorReport = (& $scannerScript -Path $goodRazorPath) | ConvertFrom-Json
    if ($goodRazorReport.totalFindings -ne 0) {
        throw "Expected 0 findings on GoodInvoiceEdit.cshtml, got $($goodRazorReport.totalFindings): $($goodRazorReport | ConvertTo-Json -Compress)"
    }

    $goodBlazorReport = (& $scannerScript -Path $goodBlazorPath) | ConvertFrom-Json
    if ($goodBlazorReport.totalFindings -ne 0) {
        throw "Expected 0 findings on GoodCounterCard.razor, got $($goodBlazorReport.totalFindings): $($goodBlazorReport | ConvertTo-Json -Compress)"
    }

    $starterReport = (& $scannerScript -Path $starterAsset) | ConvertFrom-Json
    if ($starterReport.totalFindings -ne 0) {
        throw "Expected 0 findings on assets/ui-prototype-starter.html, got $($starterReport.totalFindings): $($starterReport | ConvertTo-Json -Compress)"
    }

    Write-Output "PASS: web-frontend-agent self-test succeeded (bad fixture caught 5/5 rule classes; clean Razor, Blazor, and starter template had 0 findings)."
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit 0
