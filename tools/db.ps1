# Runs SQL against the development database.
# The connection string comes from the user-secrets of Paczka.Api (key ConnectionStrings:Paczka) or from the
# environment (ConnectionStrings__Paczka). The password goes to sqlcmd through SQLCMDPASSWORD – never on
# the command line, never printed.
#
# Usage (repo root):
#   pwsh tools/db.ps1 -Query "SELECT @@VERSION"           # ad-hoc query (database: master unless -Database)
#   pwsh tools/db.ps1 -File src/paczka/db/001_tables.sql -Database paczka
#   pwsh tools/db.ps1 -Deploy                              # all numbered scripts in src/paczka/db, in order
#   pwsh tools/db.ps1 -Test                                # throwaway <db>_Test: deploy 000–003, run db/tests/*.sql, drop
param(
    [string]$Query,
    [string]$File,
    [switch]$Deploy,
    [switch]$Test,
    [string]$Database
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dbFolder = Join-Path $root 'src/paczka/db'

function Get-ConnectionString {
    if ($env:ConnectionStrings__Paczka) { return $env:ConnectionStrings__Paczka }
    $secrets = Join-Path $env:APPDATA 'Microsoft/UserSecrets/9ceaf8fc-29fc-47d6-b2c7-de53896f0ebe/secrets.json'
    if (-not (Test-Path $secrets)) { throw "No connection string: set ConnectionStrings:Paczka in user-secrets (id 9ceaf8fc-29fc-47d6-b2c7-de53896f0ebe)." }
    $json = Get-Content $secrets -Raw | ConvertFrom-Json -AsHashtable
    $cs = $json['ConnectionStrings:Paczka']
    if (-not $cs -and $json['ConnectionStrings']) { $cs = $json['ConnectionStrings']['Paczka'] }
    if (-not $cs) { throw "ConnectionStrings:Paczka missing in user-secrets (id 9ceaf8fc-29fc-47d6-b2c7-de53896f0ebe)." }
    return $cs
}

# the framework's parser: handles quoted values (Password="a;b") and key synonyms
$builder = [System.Data.Common.DbConnectionStringBuilder]::new()
# set_ConnectionString(): the builder is a dictionary, so "$builder.ConnectionString = ..." would only add a key
$builder.set_ConnectionString((Get-ConnectionString))
function Get-Key([string[]]$names) {
    foreach ($n in $names) { if ($builder.ContainsKey($n)) { return [string]$builder[$n] } }
    return $null
}
$server = Get-Key 'Server', 'Data Source', 'Address', 'Addr'
$user = Get-Key 'User Id', 'UID', 'User'
$password = Get-Key 'Password', 'PWD'
$targetDb = Get-Key 'Database', 'Initial Catalog'
if (-not $server) { throw 'The connection string has no Server.' }
if (-not $targetDb) { throw 'The connection string has no Database.' }

$common = @('-S', $server, '-b', '-I', '-W')  # stop on error, quoted identifiers, trim padding
# UTF-8 files: the ODBC sqlcmd needs -f 65001; the newer (Go) sqlcmd reads UTF-8 by itself and has no -f
if ((& sqlcmd '-?' 2>&1 | Out-String) -match '\[-f <codepage>') { $common += @('-f', '65001') }
if ($user) { $common += @('-U', $user) } else { $common += '-E' }
if ((Get-Key 'Encrypt') -ne 'false') { $common += '-N' }
if ((Get-Key 'TrustServerCertificate') -eq 'true') { $common += '-C' }

function Invoke-Sql([string]$db, [string[]]$arguments, [string]$dbName = $targetDb) {
    $previous = $env:SQLCMDPASSWORD
    $env:SQLCMDPASSWORD = $password
    try {
        # scripts get the database name as a sqlcmd variable: $(DatabaseName)
        & sqlcmd @common -d $db -v "DatabaseName=$dbName" @arguments
        if ($LASTEXITCODE) { throw "sqlcmd failed (exit $LASTEXITCODE)" }
    }
    finally {
        if ($null -eq $previous) { Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue } else { $env:SQLCMDPASSWORD = $previous }
    }
}

# -Filter has no [0-9] ranges, hence the regex
function Get-Scripts { Get-ChildItem $dbFolder -File | Where-Object Name -Match '^\d{3}_.+\.sql$' | Sort-Object Name }

function Deploy-To([string]$dbName, [switch]$SchemaOnly) {
    foreach ($script in Get-Scripts) {
        if ($SchemaOnly -and $script.Name -like '004_*') { continue }  # no demo data in the test database
        Write-Host "== $($script.Name) -> $dbName"
        # 000 creates the database, so it runs in master; the rest in the target database
        $db = if ($script.Name -like '000_*') { 'master' } else { $dbName }
        Invoke-Sql $db @('-i', $script.FullName) $dbName
    }
}

# [string] parameters default to '' (not null), so ?? would never fall back
$adHocDb = if ($Database) { $Database } else { 'master' }

if ($Query) {
    Invoke-Sql $adHocDb @('-Q', $Query)
}
elseif ($File) {
    Invoke-Sql $adHocDb @('-i', (Resolve-Path $File))
}
elseif ($Deploy) {
    Deploy-To $targetDb
}
elseif ($Test) {
    # a throwaway database: the tests can never change the real one (identity values, locks, data)
    $testDb = "${targetDb}_Test"
    $drop = "IF DB_ID(N'$testDb') IS NOT NULL BEGIN ALTER DATABASE [$testDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$testDb]; END"
    Invoke-Sql 'master' @('-Q', $drop)
    try {
        Deploy-To $testDb -SchemaOnly
        Get-ChildItem (Join-Path $dbFolder 'tests') -Filter '*.sql' | Sort-Object Name | ForEach-Object {
            Write-Host "== $($_.Name)"
            Invoke-Sql $testDb @('-i', $_.FullName) $testDb
        }
    }
    finally {
        Invoke-Sql 'master' @('-Q', $drop)
        Write-Host "== $testDb dropped"
    }
}
else {
    Get-Help $PSCommandPath
}
