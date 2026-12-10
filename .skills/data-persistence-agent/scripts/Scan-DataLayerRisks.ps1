[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$Path = ".",

    [Parameter(Mandatory = $false)]
    [switch]$FailOnFindings
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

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

function Test-IsCommentLine {
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Line,

        [Parameter(Mandatory = $true)]
        [string]$Extension
    )

    $trimmed = $Line.TrimStart()
    if ([string]::IsNullOrEmpty($trimmed)) {
        return $true
    }

    switch ($Extension) {
        ".cs" {
            return ($trimmed.StartsWith("//") -or $trimmed.StartsWith("/*") -or $trimmed.StartsWith("*"))
        }
        ".vb" {
            return ($trimmed.StartsWith("'") -or ($trimmed -match '(?i)^REM\b'))
        }
        ".sql" {
            return ($trimmed.StartsWith("--") -or $trimmed.StartsWith("/*") -or $trimmed.StartsWith("*"))
        }
        default {
            return $false
        }
    }
}

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Target path does not exist: $Path"
}

$resolvedItem = Get-Item -LiteralPath $Path
$allowedExtensions = @(".cs", ".vb", ".sql")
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
    SqlConcatenationOrInterpolation = 0
    AddWithValuePlanCacheRisk       = 0
    StartupDatabaseMigrateRisk      = 0
    UndisposedDbConnectionRisk      = 0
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

# Compiled regex patterns
$csVbInterpolatedSqlRegex = [regex]::new('(?i)(\$@?"|@\$")\s*(SELECT|INSERT\s+INTO|UPDATE\b|DELETE\s+FROM|MERGE\s+INTO|EXEC\b|EXECUTE\b)')
$efRawInterpRegex = [regex]::new('(?i)\b(FromSqlRaw|ExecuteSqlRaw|ExecuteSqlRawAsync)\s*\(\s*(\$@?"|@\$"|string\.Format\s*\()')
$csVbConcatSqlRegex = [regex]::new('(?i)"\s*(SELECT\b|INSERT\s+INTO\b|UPDATE\s+\w+|DELETE\s+FROM\b|EXEC\s+\w+)[^"\r\n]*"\s*(\+|&)\s*\w+')
$stringFormatSqlRegex = [regex]::new('(?i)\bString\.Format\s*\(\s*@?"\s*(SELECT|INSERT|UPDATE|DELETE|EXEC)\b')
$tsqlDynamicConcatRegex = [regex]::new('(?i)(\bEXEC(UTE)?\s*\(\s*@\w+\s*\+|\bSET\s+@\w+\s*=\s*N?''\s*(SELECT|INSERT|UPDATE|DELETE)\b[^'']*''\s*\+\s*@)')

$addWithValueRegex = [regex]::new('(?i)(\.Parameters\.AddWithValue\s*\(|\bAddWithValue\s*\(\s*["'']@)')
$dbMigrateRegex = [regex]::new('(?i)\.Database\.Migrate(Async)?\s*\(')
$newConnRegex = [regex]::new('(?i)\b(new\s+(Sql|Npgsql|Sqlite|MySql|Oracle|OleDb|Odbc)Connection\s*\(|As\s+New\s+(Sql|Npgsql|Sqlite|MySql|Oracle|OleDb|Odbc)Connection\s*\()')

foreach ($file in $targetFiles) {
    $ext = $file.Extension.ToLowerInvariant()
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    $prevCodeLine = ""

    for ($i = 0; $i -lt $lines.Length; $i++) {
        $line = $lines[$i]
        $lineNum = $i + 1

        if (Test-IsCommentLine -Line $line -Extension $ext) {
            continue
        }

        if ($ext -eq ".cs" -or $ext -eq ".vb") {
            # 1. SQL string concatenation / interpolation / FromSqlRaw($"...")
            $hasSqlConcat = $csVbInterpolatedSqlRegex.IsMatch($line) -or
                            $efRawInterpRegex.IsMatch($line) -or
                            $csVbConcatSqlRegex.IsMatch($line) -or
                            $stringFormatSqlRegex.IsMatch($line)

            if ($hasSqlConcat) {
                Add-Finding `
                    -FilePath $file.FullName `
                    -Line $lineNum `
                    -RuleId "DAL001" `
                    -Rule "SqlConcatenationOrInterpolation" `
                    -Severity "High" `
                    -Snippet $line `
                    -Recommendation "Never concatenate or interpolate variables into SQL strings. Use typed SqlParameters, Dapper @Parameters, or EF Core FromSql/ExecuteSql (FormattableString)."
            }

            # 2. Parameters.AddWithValue plan-cache & implicit conversion risk
            if ($addWithValueRegex.IsMatch($line)) {
                Add-Finding `
                    -FilePath $file.FullName `
                    -Line $lineNum `
                    -RuleId "DAL002" `
                    -Rule "AddWithValuePlanCacheRisk" `
                    -Severity "Medium" `
                    -Snippet $line `
                    -Recommendation "Replace Parameters.AddWithValue with explicit SqlDbType and Size (or Precision/Scale for Decimal) to prevent plan-cache bloat and implicit conversion scans."
            }

            # 3. Database.Migrate() / Database.MigrateAsync() in startup / app bootstrap paths
            if ($dbMigrateRegex.IsMatch($line)) {
                Add-Finding `
                    -FilePath $file.FullName `
                    -Line $lineNum `
                    -RuleId "DAL003" `
                    -Rule "StartupDatabaseMigrateRisk" `
                    -Severity "High" `
                    -Snippet $line `
                    -Recommendation "Avoid automatic Database.Migrate() in application startup paths; deploy schema changes via idempotent SQL migration scripts or EF Core Migration Bundles."
            }

            # 4. Undisposed DbConnection allocations without using / Using
            if ($newConnRegex.IsMatch($line)) {
                $isUsingCurrentLine = $line -match '(?i)^\s*(await\s+)?using\b'
                $isUsingContinuation = ($prevCodeLine -match '(?i)^\s*(await\s+)?using\b') -and ($prevCodeLine.TrimEnd() -match '[,_]$')
                $isFactoryReturn = $line -match '(?i)(\breturn\s+new\b|=>\s*new\b|\bReturn\s+New\b)'

                if ((-not $isUsingCurrentLine) -and (-not $isUsingContinuation) -and (-not $isFactoryReturn)) {
                    Add-Finding `
                        -FilePath $file.FullName `
                        -Line $lineNum `
                        -RuleId "DAL004" `
                        -Rule "UndisposedDbConnectionRisk" `
                        -Severity "High" `
                        -Snippet $line `
                        -Recommendation "Wrap every DbConnection (SqlConnection, NpgsqlConnection, etc.) inside a C# 'using' / 'await using' or VB.NET 'Using ... End Using' block to prevent connection-pool exhaustion."
                }
            }
        }
        elseif ($ext -eq ".sql") {
            if ($tsqlDynamicConcatRegex.IsMatch($line)) {
                Add-Finding `
                    -FilePath $file.FullName `
                    -Line $lineNum `
                    -RuleId "DAL001" `
                    -Rule "SqlConcatenationOrInterpolation" `
                    -Severity "High" `
                    -Snippet $line `
                    -Recommendation "Avoid unparameterized dynamic SQL string concatenation; execute dynamic SQL via sys.sp_executesql with explicit @params definitions and QUOTENAME() for identifiers."
            }
        }

        $prevCodeLine = $line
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
