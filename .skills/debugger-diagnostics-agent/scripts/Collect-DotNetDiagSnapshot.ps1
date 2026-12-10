<#
.SYNOPSIS
    Deterministic .NET Crash, Deadlock, Leak & Binding Diagnostic Snapshot Collector (Windows PowerShell 5.1+).
.DESCRIPTION
    Collects host .NET SDK/runtime inventory, audits .csproj/.vbproj/App.config/Web.config for architecture bitness
    (PlatformTarget / Prefer32Bit), VB OptionStrict, assembly bindingRedirects, and IIS ANCM stdout settings, and
    scans source (.cs/.vb) plus crash logs (.log/.txt/.out/.err) for high-signal deadlock, GDI+ handle leak, and
    runtime exception signatures. Outputs a clean JSON snapshot.
    NOTE: Uses .Extension checks on Get-ChildItem -LiteralPath (never -Include with -LiteralPath).
.PARAMETER Path
    Root solution, project, or crash-log directory to inspect. Defaults to current working directory.
.PARAMETER OutputJsonPath
    Optional file path where the JSON diagnostic snapshot will be saved (UTF-8 without BOM).
.PARAMETER MaxFindingsPerCategory
    Cap per diagnostic category to prevent oversized JSON outputs on huge monorepos. Default: 50.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Path = (Get-Location).Path,

    [Parameter()]
    [string]$OutputJsonPath = "",

    [Parameter()]
    [int]$MaxFindingsPerCategory = 50
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target diagnostic path does not exist: $Path"
}

$resolvedRoot = (Resolve-Path -LiteralPath $Path).Path

# 1. Host & .NET SDK / Runtime Matrix
$dotnetSdks = @()
$dotnetRuntimes = @()
$dotnetCmd = Get-Command "dotnet" -ErrorAction SilentlyContinue
if ($dotnetCmd) {
    try {
        $dotnetSdks = @(& dotnet --list-sdks 2>$null | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        $dotnetRuntimes = @(& dotnet --list-runtimes 2>$null | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    } catch {}
}

$excludeRegex = '\\(\.git|\.vs|bin|obj|node_modules|packages)\\'
$allFiles = @()
$rootItem = Get-Item -LiteralPath $resolvedRoot
if ($rootItem.PSIsContainer) {
    $allFiles = @(Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch $excludeRegex })
} else {
    $allFiles = @($rootItem)
}

# 2. Project Bitness, TFM & OptionStrict Audit (.csproj / .vbproj)
$projectDiagnostics = @()
$projFiles = @($allFiles | Where-Object { $_.Extension -in @('.csproj', '.vbproj') })

foreach ($proj in $projFiles) {
    $raw = Get-Content -LiteralPath $proj.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $raw) { continue }

    $lang = if ($proj.Extension -ieq '.vbproj') { 'VB.NET' } else { 'C#' }
    $isSdkStyle = [bool]($raw -match '<Project\s+[^>]*Sdk\s*=')

    $tfms = @()
    foreach ($m in [regex]::Matches($raw, '<TargetFrameworks?>([^<]+)</TargetFrameworks?>')) {
        $tfms += ($m.Groups[1].Value -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    }
    foreach ($m in [regex]::Matches($raw, '<TargetFrameworkVersion>([^<]+)</TargetFrameworkVersion>')) {
        $tfms += $m.Groups[1].Value.Trim()
    }
    $tfms = @($tfms | Select-Object -Unique)

    $platformTargets = @()
    foreach ($m in [regex]::Matches($raw, '<PlatformTarget>([^<]+)</PlatformTarget>')) {
        $platformTargets += $m.Groups[1].Value.Trim()
    }
    $platformTargets = @($platformTargets | Select-Object -Unique)

    $prefer32Bit = @()
    foreach ($m in [regex]::Matches($raw, '<Prefer32Bit>([^<]+)</Prefer32Bit>')) {
        $prefer32Bit += $m.Groups[1].Value.Trim()
    }
    $prefer32Bit = @($prefer32Bit | Select-Object -Unique)

    $autoBindingRedirects = $null
    if ($raw -match '<AutoGenerateBindingRedirects>([^<]+)</AutoGenerateBindingRedirects>') {
        $autoBindingRedirects = $Matches[1].Trim()
    }

    $optionStrict = $null
    if ($lang -eq 'VB.NET' -and $raw -match '<OptionStrict>([^<]+)</OptionStrict>') {
        $optionStrict = $Matches[1].Trim()
    }

    $hasComReference = [bool]($raw -match '<COMReference\s' -or $raw -match '<Interop')
    $warnings = @()
    if ($platformTargets.Count -gt 1) {
        $warnings += "Mixed PlatformTarget values across configurations: $($platformTargets -join ', ')"
    }
    if ($hasComReference -and (($platformTargets.Count -eq 0) -or ($platformTargets -contains 'AnyCPU'))) {
        $warnings += "COMReference detected while PlatformTarget includes AnyCPU (risk of BadImageFormatException / REGDB_E_CLASSNOTREG on 64-bit OS)"
    }
    if ($lang -eq 'VB.NET' -and $optionStrict -ieq 'Off') {
        $warnings += "OptionStrict is Off in project file (high risk of runtime InvalidCastException / DBNull crashes)"
    }

    $projectDiagnostics += [PSCustomObject]([ordered]@{
        file                         = $proj.FullName
        language                     = $lang
        is_sdk_style                 = $isSdkStyle
        target_frameworks            = $tfms
        platform_targets             = $platformTargets
        prefer_32bit                 = $prefer32Bit
        auto_generate_redirects      = $autoBindingRedirects
        vb_option_strict             = $optionStrict
        has_com_reference            = $hasComReference
        architecture_binding_hazards = $warnings
    })
}

# 3. App.config / Web.config Binding Redirect & IIS Hosting Audit
$configDiagnostics = @()
$configFiles = @($allFiles | Where-Object {
    $_.Extension -ieq '.config' -and $_.Name -notmatch '^packages\.config$'
})

foreach ($cfg in $configFiles) {
    $rawCfg = Get-Content -LiteralPath $cfg.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $rawCfg) { continue }

    $redirects = @()
    $dependentMatches = [regex]::Matches($rawCfg, '(?is)<dependentAssembly>(.*?)</dependentAssembly>')
    foreach ($dep in $dependentMatches) {
        $block = $dep.Groups[1].Value
        $asmName = ""
        $oldVer = ""
        $newVer = ""
        if ($block -match 'name\s*=\s*"([^"]+)"') { $asmName = $Matches[1] }
        if ($block -match 'oldVersion\s*=\s*"([^"]+)"') { $oldVer = $Matches[1] }
        if ($block -match 'newVersion\s*=\s*"([^"]+)"') { $newVer = $Matches[1] }
        if ($asmName -or $newVer) {
            $cfgIssue = $null
            if ($oldVer -and $newVer -and ($oldVer -notmatch '-') -and ($oldVer -ne $newVer)) {
                $cfgIssue = "Single-version oldVersion '$oldVer' instead of range '0.0.0.0-$newVer'"
            }
            $redirects += [PSCustomObject]([ordered]@{
                assembly    = $asmName
                old_version = $oldVer
                new_version = $newVer
                trap_note   = $cfgIssue
            })
        }
    }

    $iisAspNetCore = $null
    if ($rawCfg -match '(?is)<aspNetCore\s+([^>]+)>') {
        $attrs = $Matches[1]
        $hostingModel = if ($attrs -match 'hostingModel\s*=\s*"([^"]+)"') { $Matches[1] } else { "inprocess (default)" }
        $stdoutEnabled = if ($attrs -match 'stdoutLogEnabled\s*=\s*"([^"]+)"') { $Matches[1] } else { "false" }
        $stdoutFile = if ($attrs -match 'stdoutLogFile\s*=\s*"([^"]+)"') { $Matches[1] } else { "" }
        $iisAspNetCore = [PSCustomObject]([ordered]@{
            hosting_model      = $hostingModel
            stdout_log_enabled = $stdoutEnabled
            stdout_log_file    = $stdoutFile
        })
    }

    $configDiagnostics += [PSCustomObject]([ordered]@{
        file                    = $cfg.FullName
        binding_redirects_count = $redirects.Count
        binding_redirects       = $redirects
        iis_aspnetcore          = $iisAspNetCore
    })
}

# 4. Source Code (.cs / .vb) Deadlock, Async, GDI+ & VB Cast Pattern Scan
$deadlockFindings = New-Object System.Collections.Generic.List[object]
$memoryGdiFindings = New-Object System.Collections.Generic.List[object]
$vbRuntimeFindings = New-Object System.Collections.Generic.List[object]

$sourceFiles = @($allFiles | Where-Object {
    $_.Extension -in @('.cs', '.vb') -and $_.Name -notmatch '\.Designer\.(cs|vb)$'
})

foreach ($src in $sourceFiles) {
    $lines = @(Get-Content -LiteralPath $src.FullName -ErrorAction SilentlyContinue)
    $fullText = $lines -join "`n"
    $hasRemoveHandler = [bool]($fullText -match '\bRemoveHandler\b')

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $trimmed = $line.Trim()
        if ($trimmed.StartsWith('//') -or $trimmed.StartsWith("'")) { continue }
        $lineNum = $i + 1

        # Deadlock / Sync-over-async & Async Void/Sub patterns
        if ($deadlockFindings.Count -lt $MaxFindingsPerCategory) {
            if ($line -match '\.(Result|Wait\s*\(|GetAwaiter\s*\(\s*\)\.GetResult\s*\()|\bTask\.Wait(All|Any)\s*\(') {
                $deadlockFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "sync_over_async_deadlock_risk"
                    snippet = $trimmed
                }))
            } elseif ($line -match '\basync\s+void\s+\w+' -or ($line -match '(?i)\bAsync\s+Sub\s+\w+' -and $line -notmatch '(?i)\bHandles\b')) {
                $deadlockFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "unobserved_async_void_or_sub"
                    snippet = $trimmed
                }))
            } elseif ($line -match '\bApplication\.DoEvents\s*\(') {
                $deadlockFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "reentrant_doevents_hazard"
                    snippet = $trimmed
                }))
            }
        }

        # GDI+ / USER handle & Event root leak patterns
        if ($memoryGdiFindings.Count -lt $MaxFindingsPerCategory) {
            if ($line -match '\.Controls\.(Clear|Remove|RemoveAt)\s*\(') {
                $memoryGdiFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "controls_remove_verify_dispose"
                    snippet = $trimmed
                }))
            } elseif ($line -match '(?i)\bnew\s+(Font|Pen|SolidBrush|LinearGradientBrush|Bitmap|Region)\s*\(' -and $line -notmatch '(?i)\busing\b') {
                $prevLine = if ($i -gt 0) { $lines[$i - 1] } else { "" }
                if ($prevLine -notmatch '(?i)\busing\b') {
                    $memoryGdiFindings.Add([PSCustomObject]([ordered]@{
                        file    = $src.FullName
                        line    = $lineNum
                        pattern = "unmanaged_gdi_allocation_without_using"
                        snippet = $trimmed
                    }))
                }
            } elseif ($src.Extension -ieq '.vb' -and $line -match '(?i)\bAddHandler\b' -and -not $hasRemoveHandler) {
                $memoryGdiFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "vb_addhandler_without_removehandler"
                    snippet = $trimmed
                }))
            }
        }

        # VB.NET Runtime Cast / Option Strict Off / IIf / DBNull patterns
        if ($src.Extension -ieq '.vb' -and $vbRuntimeFindings.Count -lt $MaxFindingsPerCategory) {
            if ($line -match '(?i)^\s*Option\s+Strict\s+Off\b' -or $line -match '(?i)\bOn\s+Error\s+Resume\s+Next\b' -or $line -match '(?i)\bIIf\s*\(') {
                $vbRuntimeFindings.Add([PSCustomObject]([ordered]@{
                    file    = $src.FullName
                    line    = $lineNum
                    pattern = "vb_runtime_cast_or_error_suppression_hazard"
                    snippet = $trimmed
                }))
            }
        }
    }
}

# 5. Crash Log & Trace File Exception Extraction (.log / .txt / .out / .err)
$logFindings = New-Object System.Collections.Generic.List[object]
$logFiles = @($allFiles | Where-Object { $_.Extension -in @('.log', '.txt', '.out', '.err') })

$exceptionRegex = '(BadImageFormatException|FileLoadException|FileNotFoundException|ObjectDisposedException|NullReferenceException|InvalidCastException|InvalidOperationException|OutOfMemoryException|Win32Exception|ExternalException|TypeInitializationException|ReflectionTypeLoadException|AggregateException|HTTP Error 500\.30|HTTP Error 500\.31|HTTP Error 502\.5|A generic error occurred in GDI\+|Error creating window handle|A second operation was started on this context|Conversion from type ''DBNull'')'

foreach ($lf in $logFiles) {
    $lines = @(Get-Content -LiteralPath $lf.FullName -ErrorAction SilentlyContinue)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($logFindings.Count -ge $MaxFindingsPerCategory) { break }
        $line = $lines[$i]
        if ($line -match $exceptionRegex) {
            $matchedToken = $Matches[1]
            $logFindings.Add([PSCustomObject]([ordered]@{
                file      = $lf.FullName
                line      = ($i + 1)
                signature = $matchedToken
                message   = $line.Trim()
            }))
        }
    }
}

$snapshot = [PSCustomObject]([ordered]@{
    generated_utc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    scanned_path  = $resolvedRoot
    host_runtime  = [PSCustomObject]([ordered]@{
        os_is_64bit     = [System.Environment]::Is64BitOperatingSystem
        powershell_ver  = $PSVersionTable.PSVersion.ToString()
        dotnet_sdks     = $dotnetSdks
        dotnet_runtimes = $dotnetRuntimes
    })
    summary       = [PSCustomObject]([ordered]@{
        projects_scanned          = $projectDiagnostics.Count
        configs_scanned           = $configDiagnostics.Count
        source_files_scanned      = $sourceFiles.Count
        log_files_scanned         = $logFiles.Count
        deadlock_async_hits       = $deadlockFindings.Count
        memory_gdi_hits           = $memoryGdiFindings.Count
        vb_runtime_hits           = $vbRuntimeFindings.Count
        crash_log_exception_hits  = $logFindings.Count
    })
    projects      = $projectDiagnostics
    configs       = $configDiagnostics
    findings      = [PSCustomObject]([ordered]@{
        deadlock_async_hazards    = $deadlockFindings.ToArray()
        memory_gdi_hazards        = $memoryGdiFindings.ToArray()
        vb_runtime_hazards        = $vbRuntimeFindings.ToArray()
        log_exception_signatures  = $logFindings.ToArray()
    })
})

$jsonOutput = $snapshot | ConvertTo-Json -Depth 8

if ($OutputJsonPath) {
    $parentDir = Split-Path -Parent $OutputJsonPath
    if ($parentDir -and -not (Test-Path -LiteralPath $parentDir)) {
        New-Item -ItemType Directory -Path $parentDir -Force | Out-Null
    }
    [System.IO.File]::WriteAllText($OutputJsonPath, $jsonOutput, (New-Object System.Text.UTF8Encoding($false)))
}

Write-Output $jsonOutput
