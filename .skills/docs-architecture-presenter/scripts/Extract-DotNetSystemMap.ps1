<#
.SYNOPSIS
    Deterministic .NET System Architecture Extractor (C# & VB.NET, .NET Framework 4.x & Modern .NET).
.DESCRIPTION
    Read-only inspector that scans a .NET solution/directory and emits a structured JSON system map:
      - Solutions (.sln/.slnx) & Projects (.csproj/.vbproj), TFMs, Languages, ProjectReferences, NuGet packages
      - Backend HTTP endpoints (Controllers, [Http*], Minimal API MapGet/Post/Put/Delete), SignalR Hubs, Workers
      - Desktop & Web UI views (WinForms Forms/UserControls, WPF XAML, Razor .cshtml, Blazor @page .razor)
      - Data layer (EF Core DbContexts & DbSet entities, Dapper/ADO.NET repositories, SQL files)
      - Config key names only (never extracts secret values)
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .skills/docs-architecture-presenter/scripts/Extract-DotNetSystemMap.ps1 -Path "." -OutFile ".skills/docs-architecture-presenter/scratch/system-map.json"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Path,

    [Parameter()]
    [string]$OutFile = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target path not found: $Path"
}

$root = (Resolve-Path -LiteralPath $Path).Path
$excludeRegex = '[\\/](\.git|bin|obj|node_modules|packages|\.vs|TestResults|\.skills|\.agents|[^\\/]*-workspace)[\\/]'

$allFiles = @(
    Get-ChildItem -LiteralPath $root -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch $excludeRegex }
)

function Get-RelPath([string]$Full) {
    $rel = $Full.Substring($root.Length).TrimStart('\', '/')
    return ($rel -replace '\\', '/')
}

# 1. Solutions
$solutions = @($allFiles | Where-Object { $_.Extension -in @('.sln', '.slnx') } | ForEach-Object { Get-RelPath $_.FullName } | Sort-Object)

# 2. Projects (.csproj / .vbproj)
$projects = New-Object System.Collections.Generic.List[object]
$projFiles = @($allFiles | Where-Object { $_.Extension -in @('.csproj', '.vbproj') } | Sort-Object FullName)

foreach ($pf in $projFiles) {
    $raw = Get-Content -LiteralPath $pf.FullName -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    if (-not $raw) { continue }

    $lang = if ($pf.Extension -eq '.vbproj') { 'VB.NET' } else { 'C#' }
    $isSdk = $raw -match '<Project\s+Sdk='
    $tfms = @()
    if ($raw -match '<TargetFrameworks>([^<]+)</TargetFrameworks>') {
        $tfms = @($Matches[1].Split(';') | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    } elseif ($raw -match '<TargetFramework>([^<]+)</TargetFramework>') {
        $tfms = @($Matches[1].Trim())
    } elseif ($raw -match '<TargetFrameworkVersion>([^<]+)</TargetFrameworkVersion>') {
        $tfms = @($Matches[1].Trim())
    }

    $outputType = if ($raw -match '<OutputType>([^<]+)</OutputType>') { $Matches[1].Trim() } else { 'Library' }
    $kind = 'ClassLibrary'
    if ($raw -match 'Microsoft\.NET\.Sdk\.Web|Microsoft\.AspNetCore') { $kind = 'WebOrApi' }
    elseif ($raw -match '<UseWindowsForms>true</UseWindowsForms>|System\.Windows\.Forms') { $kind = 'WinForms' }
    elseif ($raw -match '<UseWPF>true</UseWPF>|PresentationFramework') { $kind = 'WPF' }
    elseif ($raw -match 'Microsoft\.NET\.Test\.Sdk|xunit|nunit|MSTest') { $kind = 'TestProject' }
    elseif ($outputType -match 'Exe') { $kind = 'ConsoleOrWorker' }

    $projRefs = @([regex]::Matches($raw, '<ProjectReference\s+[^>]*Include="([^"]+)"') | ForEach-Object {
        [System.IO.Path]::GetFileNameWithoutExtension($_.Groups[1].Value)
    } | Sort-Object -Unique)

    $pkgRefs = @([regex]::Matches($raw, '<PackageReference\s+[^>]*Include="([^"]+)"') | ForEach-Object {
        $_.Groups[1].Value
    } | Sort-Object -Unique)

    $projects.Add([PSCustomObject]@{
        name              = [System.IO.Path]::GetFileNameWithoutExtension($pf.Name)
        path              = Get-RelPath $pf.FullName
        language          = $lang
        projectStyle      = if ($isSdk) { 'SDK-Style' } else { 'Legacy-MSBuild' }
        kind              = $kind
        targetFrameworks  = @($tfms)
        projectReferences = @($projRefs)
        packageCount      = $pkgRefs.Count
        keyPackages       = @($pkgRefs | Select-Object -First 15)
    })
}

# 3. Code Surface Extraction (APIs, UI Screens, Data Layer, Workers)
$endpoints    = New-Object System.Collections.Generic.List[object]
$uiScreens    = New-Object System.Collections.Generic.List[object]
$dbContexts   = New-Object System.Collections.Generic.List[object]
$entities     = New-Object System.Collections.Generic.HashSet[string]
$workers      = New-Object System.Collections.Generic.List[object]
$sqlFiles     = @($allFiles | Where-Object { $_.Extension -eq '.sql' } | ForEach-Object { Get-RelPath $_.FullName } | Sort-Object)

$codeFiles = @($allFiles | Where-Object { $_.Extension -in @('.cs', '.vb', '.xaml', '.axaml', '.cshtml', '.razor') } | Sort-Object FullName)

foreach ($cf in $codeFiles) {
    $rel = Get-RelPath $cf.FullName
    $ext = $cf.Extension.ToLowerInvariant()

    if ($ext -eq '.cshtml') {
        $uiScreens.Add([PSCustomObject]@{ name = [System.IO.Path]::GetFileNameWithoutExtension($cf.Name); kind = 'RazorView'; path = $rel })
        continue
    }

    $raw = Get-Content -LiteralPath $cf.FullName -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    if (-not $raw) { continue }

    if ($ext -eq '.razor') {
        $route = if ($raw -match '@page\s+"([^"]+)"') { $Matches[1] } else { '' }
        $uiScreens.Add([PSCustomObject]@{ name = [System.IO.Path]::GetFileNameWithoutExtension($cf.Name); kind = if ($route) { "BlazorPage ($route)" } else { 'BlazorComponent' }; path = $rel })
        continue
    }

    if ($ext -in @('.xaml', '.axaml')) {
        if ($cf.Name -notmatch '(?i)^App\.(xaml|axaml)$') {
            $uiKind = if ($ext -eq '.axaml') { 'AvaloniaView' } else { 'WpfView' }
            $uiScreens.Add([PSCustomObject]@{ name = [System.IO.Path]::GetFileNameWithoutExtension($cf.Name); kind = $uiKind; path = $rel })
        }
        continue
    }

    # Skip Designer code-behind from double-counting Forms
    if ($cf.Name -match '(?i)\.Designer\.(cs|vb)$') { continue }

    # WinForms Form / UserControl (C# & VB.NET)
    if ($raw -match '(?m)(class|Public\s+Class|Partial\s+Class)\s+([A-Za-z_][A-Za-z0-9_]*)\s*(:\s*[A-Za-z0-9_.]*(Form|UserControl)\b|\r?\n\s*Inherits\s+[A-Za-z0-9_.]*(Form|UserControl)\b)') {
        $formName = $Matches[2]
        $uiType = if ($Matches[0] -match 'UserControl') { 'WinFormsUserControl' } else { 'WinFormsForm' }
        $uiScreens.Add([PSCustomObject]@{ name = $formName; kind = $uiType; path = $rel })
    }

    # ASP.NET Core Controller routes
    $baseRoute = ''
    if ($raw -match '\[Route\("([^"]+)"\)\]') { $baseRoute = $Matches[1] }
    foreach ($m in [regex]::Matches($raw, '\[Http(Get|Post|Put|Delete|Patch)(?:\("([^"]*)"\))?\]')) {
        $verb = $m.Groups[1].Value.ToUpperInvariant()
        $sub = $m.Groups[2].Value
        $fullRoute = if ($baseRoute -and $sub) { "$baseRoute/$sub" } elseif ($baseRoute) { $baseRoute } elseif ($sub) { $sub } else { '/' }
        $endpoints.Add([PSCustomObject]@{ verb = $verb; route = $fullRoute; style = 'Controller'; path = $rel })
    }

    # Minimal API routes
    foreach ($m in [regex]::Matches($raw, '\.Map(Get|Post|Put|Delete|Patch)\(\s*"([^"]+)"')) {
        $endpoints.Add([PSCustomObject]@{ verb = $m.Groups[1].Value.ToUpperInvariant(); route = $m.Groups[2].Value; style = 'MinimalApi'; path = $rel })
    }

    # EF Core DbContext & DbSet<T> (C# and VB.NET)
    if ($raw -match '(?m)(class|Public\s+Class)\s+([A-Za-z_][A-Za-z0-9_]*)\s*(:\s*[A-Za-z0-9_.]*DbContext\b|\r?\n\s*Inherits\s+[A-Za-z0-9_.]*DbContext\b)') {
        $ctxName = $Matches[2]
        $ctxEntities = @()
        foreach ($em in [regex]::Matches($raw, 'DbSet<(?:[A-Za-z0-9_.]+\.)?([A-Za-z_][A-Za-z0-9_]*)>|DbSet\(Of\s+(?:[A-Za-z0-9_.]+\.)?([A-Za-z_][A-Za-z0-9_]*)\)')) {
            $eName = if ($em.Groups[1].Success) { $em.Groups[1].Value } else { $em.Groups[2].Value }
            if ($eName) {
                $ctxEntities += $eName
                [void]$entities.Add($eName)
            }
        }
        $dbContexts.Add([PSCustomObject]@{ name = $ctxName; entities = @($ctxEntities | Sort-Object -Unique); path = $rel })
    }

    # BackgroundService / SignalR Hubs
    if ($raw -match '(?m)(class|Public\s+Class)\s+([A-Za-z_][A-Za-z0-9_]*)\s*(:\s*[A-Za-z0-9_.]*(BackgroundService|IHostedService|Hub)\b|\r?\n\s*Inherits\s+[A-Za-z0-9_.]*(BackgroundService|Hub)\b)') {
        $wKind = if ($Matches[0] -match 'Hub') { 'SignalRHub' } else { 'BackgroundWorker' }
        $workers.Add([PSCustomObject]@{ name = $Matches[2]; kind = $wKind; path = $rel })
    }
}

# 4. Config Key Names Only (Never Secret Values!)
$configKeys = New-Object System.Collections.Generic.HashSet[string]
$cfgFiles = @($allFiles | Where-Object { $_.Name -match '(?i)^(appsettings(\.[^.]+)?\.json|App\.config|Web\.config)$' })
foreach ($cfg in $cfgFiles) {
    $raw = Get-Content -LiteralPath $cfg.FullName -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    if (-not $raw) { continue }
    if ($cfg.Extension -eq '.json') {
        try {
            $parsed = $raw | ConvertFrom-Json
            foreach ($prop in $parsed.PSObject.Properties) {
                [void]$configKeys.Add($prop.Name)
                if ($prop.Name -eq 'ConnectionStrings' -and $prop.Value) {
                    foreach ($cs in $prop.Value.PSObject.Properties) {
                        [void]$configKeys.Add("ConnectionStrings:$($cs.Name)")
                    }
                }
            }
        } catch {}
    } else {
        foreach ($cm in [regex]::Matches($raw, '<add\s+[^>]*name="([^"]+)"')) {
            [void]$configKeys.Add("ConfigName:$($cm.Groups[1].Value)")
        }
    }
}

$entityArr = @()
foreach ($e in $entities) { $entityArr += $e }
$entityArr = @($entityArr | Sort-Object)

$configArr = @()
foreach ($ck in $configKeys) { $configArr += $ck }
$configArr = @($configArr | Sort-Object)

$summary = [ordered]@{
    schemaVersion = "1.0.0"
    extractedAt   = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    systemName    = (Split-Path -Leaf $root)
    metrics       = [ordered]@{
        solutionCount    = $solutions.Count
        projectCount     = $projects.Count
        endpointCount    = $endpoints.Count
        uiScreenCount    = $uiScreens.Count
        dbContextCount   = $dbContexts.Count
        entityCount      = $entityArr.Count
        workerCount      = $workers.Count
        sqlFileCount     = $sqlFiles.Count
    }
    solutions     = @($solutions)
    projects      = $projects.ToArray()
    endpoints     = $endpoints.ToArray()
    uiScreens     = $uiScreens.ToArray()
    dbContexts    = $dbContexts.ToArray()
    entities      = $entityArr
    workers       = $workers.ToArray()
    sqlFiles      = @($sqlFiles)
    configKeys    = $configArr
}

$json = $summary | ConvertTo-Json -Depth 8
if ($OutFile) {
    $parent = Split-Path -Parent $OutFile
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    Set-Content -LiteralPath $OutFile -Value $json -Encoding UTF8
    Write-Host "[OK] System map written to $OutFile (Projects=$($projects.Count), Endpoints=$($endpoints.Count), Screens=$($uiScreens.Count), Entities=$($entities.Count))"
} else {
    Write-Output $json
}
exit 0
