-- Demo data: half of the points of each city offer cash on delivery. Runs in the project database, by hand:
--   pwsh tools/db.ps1 -Database paczka -File src/paczka/db/seed/cash_on_delivery.sql
-- An odd number cannot be halved: such cities are rounded up and down in turn, so the total is half as well
-- (a city with one point: every second such city offers it).
-- Always chooses the same points for the same list; can be run more than once. Overwrites Points.CashOnDelivery.
-- The API caches points for 5 minutes.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

WITH Ranked AS
(
    SELECT PointId, City, CashOnDelivery,
           COUNT(*) OVER (PARTITION BY City) AS InCity,
           -- a fixed order that does not follow the point numbers
           ROW_NUMBER() OVER (PARTITION BY City ORDER BY HASHBYTES('SHA2_256', PointCode), PointId) AS Nr
    FROM dbo.Points
),
OddCities AS
(
    SELECT City, ROW_NUMBER() OVER (ORDER BY City) % 2 AS RoundUp
    FROM dbo.Points
    GROUP BY City
    HAVING COUNT(*) % 2 = 1
),
Chosen AS
(
    SELECT r.CashOnDelivery, CAST(CASE WHEN r.Nr <= r.InCity / 2 + ISNULL(o.RoundUp, 0) THEN 1 ELSE 0 END AS BIT) AS Offered
    FROM Ranked r
    LEFT JOIN OddCities o ON o.City = r.City
)
UPDATE Chosen SET CashOnDelivery = Offered WHERE CashOnDelivery <> Offered;
PRINT CONCAT('changed points: ', @@ROWCOUNT);

IF EXISTS (SELECT 1 FROM dbo.Points GROUP BY City HAVING ABS(2 * SUM(CAST(CashOnDelivery AS INT)) - COUNT(*)) > 1)
    THROW 52000, 'A city is not split in half - rolled back.', 1;

COMMIT;

SELECT COUNT(*) AS Points, SUM(CAST(CashOnDelivery AS INT)) AS WithCashOnDelivery,
       CAST(100.0 * SUM(CAST(CashOnDelivery AS INT)) / NULLIF(COUNT(*), 0) AS DECIMAL(5, 2)) AS [Percent]
FROM dbo.Points;
GO
