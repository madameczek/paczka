# Database – create, update, test

SQL Server 2022 (compatibility level 160 is required). All DB access goes through stored procedures.
**The .NET apps never create or migrate the database** – it is deployed by hand with these scripts. At start-up the
API only checks that the connection string is set; a missing database shows up as 503 on the first request.

## Scripts (run in this order)

| Script | Runs in | Does |
|---|---|---|
| `000_create_database.sql` | `master` | creates the database with collation `Polish_100_CI_AS`, compatibility level 160 |
| `001_tables.sql` | target DB | `Points`, `Parcels` – creates missing tables only; no data |
| `003_procs.sql` | target DB | `sp_GetPoints`, `sp_SaveParcel`, `sp_GetParcel` |
| `seed/cash_on_delivery.sql` | target DB | demo data, only by hand (see Points) |
| `tests/procs_test.sql` | `*_Test` DB only | checks of the procedures; refuses to run anywhere else |

All scripts can be run more than once. The database name is the sqlcmd variable `$(DatabaseName)`.

## Prerequisites
- `sqlcmd` on the PATH.
- A SQL login that may create databases (`dbcreator` role) – or a database created by an admin with collation
  `Polish_100_CI_AS`; `000` then only checks it.

## Connection string – the database name comes from it
`tools/db.ps1` and the API read the same key, so both use the same database. The name is `Database=` in the string.

| Source | Key | Note |
|---|---|---|
| environment variable | `ConnectionStrings__Paczka` | used first by `db.ps1`; wins over user-secrets in the apps too |
| user-secrets (id in `Paczka.Api.csproj`) | `ConnectionStrings:Paczka` | fallback; used by the API |

Never in `appsettings*.json`. Example:
`Server=myserver;Database=paczka;User Id=...;Password=...;TrustServerCertificate=true`
(no `User Id` = Windows authentication).

```powershell
# a) env var for this shell only – leaves the user-secrets database alone (good for a second database)
$env:ConnectionStrings__Paczka = "<connection string>"

# b) env var, permanent for your Windows user (new shells see it; remove it with the same call and $null)
[Environment]::SetEnvironmentVariable('ConnectionStrings__Paczka', '<connection string>', 'User')

# c) user-secrets – changes the database for db.ps1 AND the API
dotnet user-secrets set --project src/paczka/Paczka.Api "ConnectionStrings:Paczka" "<connection string>"
```

The password goes to sqlcmd through `SQLCMDPASSWORD` – never on the command line, never printed.

## Create a new database (from the repo root)

```powershell
pwsh tools/db.ps1 -Deploy        # 000 → 003 in order
```

Or run the scripts one by one (`-File` runs in `master` unless `-Database` is given):

```powershell
pwsh tools/db.ps1 -File src/paczka/db/000_create_database.sql
pwsh tools/db.ps1 -File src/paczka/db/001_tables.sql  -Database paczka
pwsh tools/db.ps1 -File src/paczka/db/003_procs.sql   -Database paczka
```

## Points
The repository has no point data. Load your own into `dbo.Points` before starting the app. Required columns: `PointId`
(number), `PointCode` (unique, up to 15 characters) and `City`; without `Latitude` / `Longitude` a point is not on the map.

```sql
INSERT INTO dbo.Points (PointId, PointCode, City, ZipCode, StreetName, BuildingNumber, Latitude, Longitude, OpeningHours)
VALUES (900001, 'ZZ-900001', N'Warszawa', '00-001', N'Przykładowa', N'1', 52.2297000, 21.0122000, N'Pn-Pt:09:00-18:00');
```

`CashOnDelivery` says whether a point takes parcels with cash on delivery; it is off unless set. For a demo, this switches
it on for half of the points of each city:

```powershell
pwsh tools/db.ps1 -Database paczka -File src/paczka/db/seed/cash_on_delivery.sql
```

## Check and test

```powershell
pwsh tools/db.ps1 -Database paczka -Query "SELECT City, COUNT(*) AS Points FROM dbo.Points GROUP BY City"
pwsh tools/db.ps1 -Test          # creates <db>_Test, deploys 000–003, runs tests/*.sql, drops it
```

`-Test` never touches the real database (identity values and data stay as they are).

## Run the API on it
In the same shell (so the env var is visible), from `src/paczka`:
`dotnet run --project Paczka.Api` → REST on `http://localhost:5080/api/v1`. Points are cached for 5 minutes, so new data shows up within that time.

## Update an existing database
`pwsh tools/db.ps1 -Deploy` again: procedures are updated (`CREATE OR ALTER`), missing tables are created. **A changed column in an existing table is not applied** – write a
migration script for it.

## Without db.ps1 (SSMS / Azure Data Studio)
Only `000` uses the name: turn on SQLCMD mode (SSMS: Query → SQLCMD Mode), add `:setvar DatabaseName paczka`
at the top of `000` and run it with `master` selected. Scripts `001` and `003` have no name in them – they run in the
**selected** database, so switch the database dropdown to the new one before each (otherwise they land in `master`
or the old database). Same with plain sqlcmd:
`sqlcmd -S <server> -d master -v DatabaseName=paczka -I -f 65001 -i 000_create_database.sql`
(`-I` quoted identifiers and `-f 65001` UTF-8 are required – Polish city names and the computed-column index).

## Remove a database

```powershell
pwsh tools/db.ps1 -Query "ALTER DATABASE [paczka] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [paczka];"
```
