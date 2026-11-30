-- Creates the project database (arch §3.1, D13). Runs in master. Can be run more than once.
-- Collation Polish_100_CI_AS at database level: tables and procedures compare city names case-insensitively,
-- accent-sensitively, with Polish rules ("BYDGOSZCZ" = "Bydgoszcz", "Lodz" <> "Łódź").
-- tempdb keeps the SERVER collation (e.g. SQL_Latin1_General_CP1_CI_AS), so text columns of
-- temp tables in the procedures are declared COLLATE DATABASE_DEFAULT.
-- Database name: sqlcmd variable $(DatabaseName), set by tools/db.ps1 from the connection string.
SET NOCOUNT ON;

IF DB_ID(N'$(DatabaseName)') IS NULL
BEGIN
    DECLARE @sql NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(N'$(DatabaseName)') + N' COLLATE Polish_100_CI_AS;';
    EXEC sys.sp_executesql @sql;
    PRINT 'Database $(DatabaseName) created.';
END
ELSE IF (SELECT collation_name FROM sys.databases WHERE name = N'$(DatabaseName)') <> N'Polish_100_CI_AS'
    THROW 50000, 'Database $(DatabaseName) exists with another collation – expected Polish_100_CI_AS.', 1;
ELSE
    PRINT 'Database $(DatabaseName) already exists.';
GO

-- compatibility level 160 (SQL Server 2022)
IF (SELECT compatibility_level FROM sys.databases WHERE name = N'$(DatabaseName)') < 160
BEGIN
    DECLARE @sql NVARCHAR(MAX) = N'ALTER DATABASE ' + QUOTENAME(N'$(DatabaseName)') + N' SET COMPATIBILITY_LEVEL = 160;';
    EXEC sys.sp_executesql @sql;
END
GO
