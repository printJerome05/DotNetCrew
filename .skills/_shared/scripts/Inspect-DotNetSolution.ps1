<#
.SYNOPSIS
    Deterministic .NET Solution & Project Reconnaissance Script (Windows PowerShell 5.1+ compatible).
.DESCRIPTION
    Scans a target directory for .sln, .slnx, .csproj, .vbproj, Directory.Build.props, packages.config,
    App.config, and Web.config. Outputs a structured JSON profile identifying C# vs VB.NET, SDK-style vs
    legacy .NET Framework, target frameworks (TFMs), app types (WinForms, WPF, ASP.NET Core, Blazor, Console,
    Worker, Test), and available build tools (dotnet CLI & MSBuild.exe).
.PARAMETER Path
    Root directory to scan. Defaults to current working directory.
.PARAMETER OutputJsonPath
    Optional file path to save the JSON profile (e.g. .skills/_shared/memory/solution-profile.json).
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Path = (Get-Location).Path,

    [Parameter()]
    [string]$OutputJsonPath = ""
)

$ErrorActionPreference = "Stop"
$resolvedRoot = (Resolve-Path -LiteralPath $Path).Path

function Find-MSBuildPath {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path -LiteralPath $vswhere) {
        try {
            $found = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" 2>$null | Select-Object -First 1
            if ($found -and (Test-Path -LiteralPath $found)) { return $found }
        } catch {}
    }
    $cmd = Get-Command "msbuild.exe" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$dotnetCmd = Get-Command "dotnet" -ErrorAction SilentlyContinue
$dotnetSdks = @()
if ($dotnetCmd) {
    try {
        $dotnetSdks = @(& dotnet --list-sdks 2>$null | ForEach-Object { ($_ -split '\s+')[0] } | Where-Object { $_ })
    } catch {}
}
$msbuildPath = Find-MSBuildPath

$excludePattern = '\\(\.git|\.vs|bin|obj|node_modules|\.skills|packages)\\'
$slnFiles = @(Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in @('.sln', '.slnx') -and $_.FullName -notmatch $excludePattern } |
    ForEach-Object { $_.FullName })

$projFiles = @(Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in @('.csproj', '.vbproj') -and $_.FullName -notmatch $excludePattern })

$projects = @()
foreach ($proj in $projFiles) {
    $raw = Get-Content -LiteralPath $proj.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $raw) { continue }

    $lang = if ($proj.Extension -ieq ".vbproj") { "VB.NET" } else { "C#" }
    $isSdkStyle = [bool]($raw -match '<Project\s+[^>]*Sdk\s*=')

    $tfms = @()
    foreach ($m in [regex]::Matches($raw, '<TargetFrameworks?>([^<]+)</TargetFrameworks?>')) {
        $tfms += ($m.Groups[1].Value -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    }
    foreach ($m in [regex]::Matches($raw, '<TargetFrameworkVersion>([^<]+)</TargetFrameworkVersion>')) {
        $tfms += $m.Groups[1].Value.Trim()
    }
    $tfms = @($tfms | Select-Object -Unique)

    $appKinds = @()
    if ($raw -match 'Microsoft\.NET\.Sdk\.Web' -or $raw -match 'System\.Web\.Mvc' -or (Test-Path (Join-Path $proj.DirectoryName "Web.config"))) {
        $appKinds += "Web/ASP.NET"
    }
    if ($raw -match '<UseWindowsForms>\s*true\s*</UseWindowsForms>' -or $raw -match 'System\.Windows\.Forms') {
        $appKinds += "WinForms"
    }
    if ($raw -match '<UseWPF>\s*true\s*</UseWPF>' -or $raw -match 'PresentationFramework') {
        $appKinds += "WPF"
    }
    if ($raw -match 'Microsoft\.NET\.Sdk\.BlazorWebAssembly' -or $raw -match '\.razor') {
        $appKinds += "Blazor"
    }
    if ($raw -match 'Microsoft\.NET\.Sdk\.Worker' -or $raw -match 'BackgroundService' -or $raw -match 'ServiceBase') {
        $appKinds += "Worker/WindowsService"
    }
    if ($raw -match 'xunit|nunit|MSTest\.TestFramework|Microsoft\.NET\.Test\.Sdk') {
        $appKinds += "Test"
    }
    if ($appKinds.Count -eq 0) {
        if ($raw -match '<OutputType>\s*Exe\s*</OutputType>') { $appKinds += "Console" }
        else { $appKinds += "ClassLibrary" }
    }

    $optionStrict = $null
    if ($lang -eq "VB.NET") {
        if ($raw -match '<OptionStrict>([^<]+)</OptionStrict>') {
            $optionStrict = $Matches[1].Trim()
        } else {
            $optionStrict = "Unspecified (Default Off Risk!)"
        }
    }

    $nullable = if ($raw -match '<Nullable>([^<]+)</Nullable>') { $Matches[1].Trim() } else { "Unspecified" }
    $hasPackagesConfig = Test-Path -LiteralPath (Join-Path $proj.DirectoryName "packages.config")
    $designerCount = @(Get-ChildItem -LiteralPath $proj.DirectoryName -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { ($_.Name -like '*.Designer.cs' -or $_.Name -like '*.Designer.vb') -and $_.FullName -notmatch '\\(bin|obj)\\' }).Count

    $projects += [PSCustomObject]@{
        name              = $proj.BaseName
        path              = $proj.FullName
        language          = $lang
        isSdkStyle        = $isSdkStyle
        targetFrameworks  = $tfms
        appKinds          = $appKinds
        nullable          = $nullable
        optionStrict      = $optionStrict
        hasPackagesConfig = $hasPackagesConfig
        designerFileCount = $designerCount
        recommendedTool   = if ($isSdkStyle) { "dotnet" } else { "msbuild" }
    }
}

$profile = [PSCustomObject]@{
    scannedAt         = (Get-Date).ToString("o")
    rootPath          = $resolvedRoot
    solutionFiles     = $slnFiles
    projectCount      = $projects.Count
    hasDirectoryProps = (Test-Path -LiteralPath (Join-Path $resolvedRoot "Directory.Build.props"))
    tooling           = [PSCustomObject]@{
        dotnetAvailable  = [bool]$dotnetCmd
        dotnetSdks       = $dotnetSdks
        msbuildAvailable = [bool]$msbuildPath
        msbuildPath      = $msbuildPath
    }
    languagesDetected = @($projects | ForEach-Object { $_.language } | Select-Object -Unique)
    projects          = $projects
}

$json = $profile | ConvertTo-Json -Depth 6
if ($OutputJsonPath) {
    $parent = Split-Path -Parent $OutputJsonPath
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    Set-Content -LiteralPath $OutputJsonPath -Value $json -Encoding UTF8
}
Write-Output $json
