# Polyglot MSBuild Governance, Central Package Management & CI/CD Pipelines

## Table of Contents
1. [`Directory.Build.props` for Mixed C# & VB.NET Repositories](#1-directorybuildprops-for-mixed-c--vbnet-repositories)
2. [Central Package Management (`Directory.Packages.props`) & Transitive Pinning](#2-central-package-management-directorypackagesprops--transitive-pinning)
3. [Deterministic Builds, PDB Symbols, SourceLink & Semantic Versioning](#3-deterministic-builds-pdb-symbols-sourcelink--semantic-versioning)
4. [Modern SDK-Style GitHub Actions & Azure DevOps Pipelines (`dotnet` CLI)](#4-modern-sdk-style-github-actions--azure-devops-pipelines-dotnet-cli)
5. [Legacy `.NET Framework 4.x` Pipelines (`nuget.exe` + `MSBuild.exe` + `vstest.console.exe`)](#5-legacy-net-framework-4x-pipelines-nugetexe--msbuildexe--vstestconsoleexe)
6. [Mixed Hybrid Solution Build Strategy (`.NET Framework 4.8` + `.NET 8/9/10`)](#6-mixed-hybrid-solution-build-strategy-net-framework-48--net-8910)

---

## 1. `Directory.Build.props` for Mixed C# & VB.NET Repositories

MSBuild automatically imports `Directory.Build.props` from the repository root into **every** `.csproj` and `.vbproj` in the directory tree. In polyglot C# + VB.NET solutions, placing C#-only settings unconditionally at root causes confusing warnings or breaks VB compilation, while omitting VB settings lets legacy files slip back into `Option Strict Off`.

### Production-Grade Polyglot `Directory.Build.props`

```xml
<Project>
  <PropertyGroup>
    <Deterministic>true</Deterministic>
    <Features>strict</Features>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>

    <!-- Always emit portable PDBs so production stack traces preserve exact file & line numbers -->
    <DebugType>portable</DebugType>
    <DebugSymbols>true</DebugSymbols>

    <!-- Native SourceLink metadata (built into .NET 8+ SDK) -->
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>
  </PropertyGroup>

  <!-- Gate ContinuousIntegrationBuild strictly on CI runners so local Visual Studio F5 source paths work -->
  <PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true' or '$(TF_BUILD)' == 'True' or '$(CI)' == 'true'">
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>

  <!-- C# Only -->
  <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.csproj'">
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <!-- VB.NET Only -->
  <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.vbproj'">
    <OptionStrict>On</OptionStrict>
    <OptionExplicit>On</OptionExplicit>
    <OptionInfer>On</OptionInfer>
    <OptionCompare>Binary</OptionCompare>
  </PropertyGroup>

  <!-- Test Project Overrides (Detected by Naming Convention or IsTestProject) -->
  <PropertyGroup Condition="$(MSBuildProjectName.EndsWith('.Tests')) or $(MSBuildProjectName.EndsWith('.IntegrationTests'))">
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
</Project>
```

> **Note on Nested `Directory.Build.props`:** MSBuild stops searching upward at the first `Directory.Build.props` it finds. If a subdirectory (`tests/Directory.Build.props`) needs overrides, its very first line inside `<Project>` must import the parent:
> `<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />`

---

## 2. Central Package Management (`Directory.Packages.props`) & Transitive Pinning

In multi-project solutions, version drift across `.csproj` and `.vbproj` files causes `FileLoadException` binding mismatches and partial CVE patching. Enable **Central Package Management (CPM)** in SDK-style repositories (NuGet 6.2+ / `.NET 7+` SDK / VS 2022 17.2+):

```xml
<!-- Directory.Packages.props at repository root -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <!-- Allows overriding vulnerable transitive NuGet dependencies centrally without making them direct code dependencies -->
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>

  <ItemGroup>
    <PackageVersion Include="Dapper" Version="2.1.35" />
    <PackageVersion Include="Microsoft.Data.SqlClient" Version="5.2.2" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="8.0.11" />
    <PackageVersion Include="Serilog.AspNetCore" Version="8.0.3" />
    <PackageVersion Include="xunit" Version="2.9.2" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />
  </ItemGroup>
</Project>
```

Individual `.csproj` and `.vbproj` files then declare `<PackageReference Include="Dapper" />` **without a `Version` attribute**.
- **Legacy `packages.config` Caveat:** CPM only applies to `PackageReference` projects. Legacy `.NET Framework` non-SDK projects still using `packages.config` should be migrated to `<RestoreProjectStyle>PackageReference</RestoreProjectStyle>` (or SDK-style `.csproj`/`.vbproj` targeting `net48`) before enabling CPM across them.

---

## 3. Deterministic Builds, PDB Symbols, SourceLink & Semantic Versioning

1. **Never Strip PDB Symbols (`<DebugType>none</DebugType>`):**
   - Setting `<DebugType>none</DebugType>` in `Release` saves a few kilobytes on disk at the cost of turning production exceptions into unactionable `at OrderService.SubmitAsync() + 0x1a4` offsets.
   - Use `<DebugType>portable</DebugType>` (publishes clean `.pdb` sidecars) or `<DebugType>embedded</DebugType>` (embeds symbols directly inside the `.dll`/`.exe` for single-file desktop tools and NuGet packages).
2. **SourceLink:**
   - `.NET 8+` SDK bundles SourceLink out of the box when `<PublishRepositoryUrl>true</PublishRepositoryUrl>` is enabled. For `.NET 6/7` or `.NET Framework` SDK-style builds, add `<PackageReference Include="Microsoft.SourceLink.GitHub" Version="8.0.0" PrivateAssets="All" />` (or `Microsoft.SourceLink.AzureRepos.Git`).
3. **Semantic Versioning & Build Provenance:**
   - Stamp every CI build with both a SemVer `Version` and the exact Git commit SHA in `SourceRevisionId` / `InformationalVersion`:
     `dotnet publish -c Release -p:Version=2.4.1 -p:SourceRevisionId=$(git rev-parse --short HEAD)`
   - Expose `typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion` in startup logs and internal diagnostics so support teams never guess which commit is running in production.

---

## 4. Modern SDK-Style GitHub Actions & Azure DevOps Pipelines (`dotnet` CLI)

### Production GitHub Actions Workflow (`.github/workflows/ci-release.yml`)

```yaml
name: .NET Build, Test, Audit & Artifact Publish

on:
  push:
    branches: [ main ]
  pull_request:
    branches: [ main ]

env:
  DOTNET_NOLOGO: true
  DOTNET_SKIP_FIRST_TIME_EXPERIENCE: true
  DOTNET_CLI_TELEMETRY_OPTOUT: true

jobs:
  build-and-verify:
    runs-on: ubuntu-latest # Use windows-latest if solution includes net8.0-windows WinForms/WPF projects!
    steps:
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0

      - name: Setup .NET SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'
          cache: true

      - name: Restore Dependencies
        run: dotnet restore

      - name: Security Gate - Check Vulnerable NuGet Packages
        run: dotnet list package --vulnerable --include-transitive

      - name: Build Release
        run: dotnet build --no-restore -c Release -warnaserror

      - name: Run Automated Tests with TRX Logger
        run: dotnet test --no-build -c Release --logger "trx;LogFileName=test-results.trx" --results-directory ./TestResults

      - name: Publish Web API Artifact
        if: github.ref == 'refs/heads/main'
        run: |
          dotnet publish src/App.Api/App.Api.csproj \
            --no-restore -c Release \
            -p:SourceRevisionId=${{ github.sha }} \
            -o ./artifacts/api

      - name: Build EF Core Self-Contained Migration Bundle
        if: github.ref == 'refs/heads/main'
        run: |
          dotnet tool restore
          dotnet ef migrations bundle \
            --project src/App.Infrastructure/App.Infrastructure.csproj \
            --startup-project src/App.Api/App.Api.csproj \
            --configuration Release \
            --self-contained -r linux-x64 \
            --output ./artifacts/migrations/efbundle

      - name: Upload Immutable Build Artifacts
        if: github.ref == 'refs/heads/main'
        uses: actions/upload-artifact@v4
        with:
          name: release-${{ github.sha }}
          path: ./artifacts/
          if-no-files-found: error
```

> **Crucial Rule ("Build Once, Deploy Many"):** Never re-run `dotnet build` or `dotnet publish` separately for Staging and Production! Publish **one immutable artifact** keyed by Git SHA, promote that exact binary archive to Staging, run smoke tests, and promote the identical bytes to Production with environment-specific config injected externally.

---

## 5. Legacy `.NET Framework 4.x` Pipelines (`nuget.exe` + `MSBuild.exe` + `vstest.console.exe`)

Classic non-SDK `.csproj` and `.vbproj` projects targeting `net472`/`net48` (especially WinForms with `.licx` third-party licenses, COM `<COMReference>` entries, EDMX models, or ASP.NET `System.Web` WebDeploy packages) **cannot** be built via `dotnet build` on Linux. Run them on a Windows runner using full Visual Studio `MSBuild.exe`:

```yaml
jobs:
  netfx-windows-build:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@v4

      - name: Setup MSBuild & NuGet CLI
        uses: microsoft/setup-msbuild@v2

      - name: Setup NuGet.exe for packages.config Restore
        uses: NuGet/setup-nuget@v2

      - name: Restore Legacy packages.config & PackageReference
        run: nuget restore LegacyErp.sln -NonInteractive

      - name: Stamp AssemblyInfo Version (PowerShell 5.1)
        shell: powershell
        run: |
          $sha = "${env:GITHUB_SHA}".Substring(0, 7)
          Write-Host "Building commit $sha"

      - name: Build Solution in Release Mode via MSBuild.exe
        run: >
          msbuild LegacyErp.sln
          /m
          /p:Configuration=Release
          /p:Platform="Any CPU"
          /p:DebugType=pdb-only
          /p:DebugSymbols=true
          /nr:false

      - name: Execute MSTest / NUnit / xUnit Suites via vstest.console.exe
        shell: powershell
        run: |
          $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
          $vsPath  = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
          $vstest  = Join-Path $vsPath "Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe"
          $testDlls = Get-ChildItem -LiteralPath . -Recurse -File |
            Where-Object { ($_.Extension -eq '.dll') -and ($_.FullName -match '[\\/]bin[\\/]Release[\\/]') -and ($_.Name -match '\.Tests\.dll$') } |
            ForEach-Object { $_.FullName }
          if ($testDlls.Count -gt 0) {
            & $vstest $testDlls /Logger:trx
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
          }
```

- **Why `/nr:false` Matters on CI:** MSBuild defaults to Node Reuse (`/nr:true`), leaving lingering `MSBuild.exe` worker processes holding file locks after the step finishes—pass `/nr:false` on CI runners to prevent sporadic workspace cleanup hangs.

---

## 6. Mixed Hybrid Solution Build Strategy (`.NET Framework 4.8` + `.NET 8/9/10`)

During incremental Strangler-Fig modernizations (e.g., a legacy VB.NET `net48` WinForms client sharing a `netstandard2.0` contracts library with a new `net8.0` C# ASP.NET Core Web API):
1. Build the entire `.sln` on `windows-latest` using Visual Studio `MSBuild.exe` (which natively builds **both** legacy `net48` projects and modern `net8.0` SDK projects as long as the matching `.NET` SDK is installed via `actions/setup-dotnet`).
2. Or split CI into two fast parallel jobs:
   - `linux-api-ci` (`ubuntu-latest`): builds/tests `App.Contracts.csproj` + `App.Api.csproj` + builds the Linux container & EF migration bundle.
   - `windows-desktop-ci` (`windows-latest`): builds/tests/signs `App.Contracts.csproj` + `LegacyClient.WinForms.vbproj` and packages the ClickOnce/Velopack installer.
