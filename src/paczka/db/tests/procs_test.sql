-- Tests of the procedures. Run: pwsh tools/db.ps1 -Test
-- db.ps1 runs this in a throwaway database (<db>_Test: scripts 000–003) and drops it afterwards,
-- so identity values and locks never touch the real database. Inside, the main part still runs in one
-- transaction; expected errors each get their own (with XACT_ABORT ON an error dooms the transaction).
-- A failed check THROWs (sqlcmd -b → non-zero exit code); the last line prints "ALL TESTS PASSED".
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF DB_NAME() NOT LIKE N'%[_]Test'
    THROW 51000, 'Run the tests through tools/db.ps1 -Test (a throwaway *_Test database), never on a real one.', 1;

-- start from empty tables
DELETE FROM dbo.Parcels;
DELETE FROM dbo.Points;

DECLARE @Key UNIQUEIDENTIFIER, @Hash BINARY(32) = HASHBYTES('SHA2_256', 'request 1'), @Token CHAR(22) = 'AbcdefghijklmnopqrstuV';
DECLARE @n INT, @m INT, @rc INT, @ParcelNumber CHAR(13), @PointId INT, @Code VARCHAR(15), @Id INT;
-- made-up points
INSERT INTO dbo.Points (PointId, PointCode, PointType, City) VALUES 
    (900001, 'ZZ-900001-A1-01', 'PPP', N'Warszawa'),
    (900002, 'ZZ-900002-A1-02', 'PPP', N'Warszawa'),
    (900003, 'ZZ-900003-A1-03', 'PPP', N'Kraków');
UPDATE dbo.Points SET CashOnDelivery = 1 WHERE PointId = 900002;  -- the others do not offer it

/* ---- sp_GetPoints ---- */
CREATE TABLE #Got (PointId INT, PointCode VARCHAR(15), City NVARCHAR(50), District NVARCHAR(50), Province NVARCHAR(30),
    ZipCode CHAR(6), StreetName NVARCHAR(60), BuildingNumber NVARCHAR(20), Latitude DECIMAL(9,7), Longitude DECIMAL(10,7),
    OpeningHours NVARCHAR(100), Location NVARCHAR(250), CashOnDelivery BIT, Available BIT);
INSERT INTO #Got EXEC dbo.sp_GetPoints @City = N'warszawa';
IF (SELECT COUNT(*) FROM #Got) <> 2 THROW 51020, 'T5 sp_GetPoints(warszawa) should return 2 points', 1;
DELETE FROM #Got;
INSERT INTO #Got EXEC dbo.sp_GetPoints;
IF (SELECT COUNT(*) FROM #Got) <> (SELECT COUNT(*) FROM dbo.Points) THROW 51021, 'T5 sp_GetPoints() should return all points', 1;
PRINT 'ok  T5 sp_GetPoints: one city (any case) / all';

/* ---- sp_SaveParcel: save a parcel, number rule ---- */
SELECT TOP (1) @Code = PointCode, @PointId = PointId FROM dbo.Points WHERE City = N'Warszawa' ORDER BY PointId;
DECLARE @Resolved VARCHAR(15);
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = @Code, @BoxSize = 'M', @PackValuePln = 100, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1390,
    @RecipientFirstName = N'Jan', @RecipientLastName = N'Testowy', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Test Sp. z o.o.', @SenderEmail = N'nadawca.test@example.com', @SenderPhone = '500600701',
    @SenderStreet = N'Marszałkowska', @SenderBuilding = N'1', @SenderCity = N'Warszawa', @SenderPostCode = '00-624',
    @ParcelNumber = @ParcelNumber OUTPUT, @PointId = @n OUTPUT, @ResolvedPointCode = @Resolved OUTPUT;
SELECT @Id = ParcelId FROM dbo.Parcels WHERE ParcelNumber = @ParcelNumber;
IF @rc <> 0 OR @n <> @PointId OR @Resolved <> @Code THROW 51030, 'T6 sp_SaveParcel: return 0, PointId and code of the point', 1;
IF @ParcelNumber NOT LIKE 'PA' + REPLICATE('[0-9]', 11) OR SUBSTRING(@ParcelNumber, 3, 10) <> RIGHT('0000000000' + CAST(@Id AS VARCHAR(10)), 10)
    THROW 51031, 'T6 parcel number should be PA + 10 digits of the ID + check digit', 1;
PRINT CONCAT('ok  T6 sp_SaveParcel: ID ', @Id, ' -> ', @ParcelNumber);

-- code in lower case resolves to the stored spelling
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = 'x', @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001';
IF @rc <> 1 THROW 51033, 'T7 unknown PointCode should return 1', 1;

-- OUTPUT parameters are reset: a caller's stale value must not skip the unknown-point check
DECLARE @StaleId INT = @PointId, @StaleCode CHAR(13) = 'PA00000000017';
SET @m = (SELECT COUNT(*) FROM dbo.Parcels);
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = 'XX-000000-X0-00', @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ParcelNumber = @StaleCode OUTPUT, @PointId = @StaleId OUTPUT;
IF @rc <> 1 OR @StaleId IS NOT NULL OR @StaleCode IS NOT NULL OR (SELECT COUNT(*) FROM dbo.Parcels) <> @m
    THROW 51039, 'T7b a stale @PointId must not skip the unknown-point check; outputs reset; no row', 1;

-- a code longer than 15 characters is not cut down to a valid one
DECLARE @Long NVARCHAR(50) = CONCAT(@Code, N'XYZ');
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = @Long, @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001';
IF @rc <> 1 THROW 51040, 'T7c a code with extra characters should be unknown (1), not truncated', 1;
SET @m = (SELECT COUNT(*) FROM dbo.Parcels);
SET @Code = LOWER(@Code);
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = @Code, @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ResolvedPointCode = @Resolved OUTPUT;
IF @rc <> 0 OR @Resolved COLLATE Polish_100_CS_AS <> UPPER(@Code) THROW 51034, 'T7 lower-case code should resolve to the stored spelling', 1;
IF (SELECT COUNT(*) FROM dbo.Parcels) <> @m + 1 THROW 51035, 'T7 an unknown point must not insert a row', 1;

-- cash on delivery only where the point offers it
SET @m = (SELECT COUNT(*) FROM dbo.Parcels);
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = 'ZZ-900003-A1-03', @BoxSize = 'S', @PackValuePln = 0, @CodAmountGrosze = 2310, @TransferDescription = N'T',
    @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ParcelNumber = @StaleCode OUTPUT, @PointId = @StaleId OUTPUT;
IF @rc <> 3 OR @StaleId IS NOT NULL OR @StaleCode IS NOT NULL OR (SELECT COUNT(*) FROM dbo.Parcels) <> @m
    THROW 51041, 'T7d COD at a point without it should return 3 and save nothing', 1;
SET @Key = NEWID();
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = 'ZZ-900002-A1-02', @BoxSize = 'S', @PackValuePln = 0, @CodAmountGrosze = 2310, @TransferDescription = N'T',
    @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001';
IF @rc <> 0 OR (SELECT COUNT(*) FROM dbo.Parcels) <> @m + 1 THROW 51042, 'T7d COD at a point that offers it should be saved', 1;
PRINT 'ok  T7d COD only at a point that offers it: 3 without a row / saved';
PRINT 'ok  T7 unknown point = 1 without a row; stale OUTPUT values reset; over-long code = 1; lower-case code accepted';

-- check digit: the same numbers as in ParcelNumberFormatTests.cs
DECLARE @Numbers TABLE (ParcelId INT, Expected CHAR(13));
INSERT INTO @Numbers VALUES (1001, 'PA00000010016'), (2500001, 'PA00025000016'), (2147000000, 'PA21470000000');
SET IDENTITY_INSERT dbo.Parcels ON;
INSERT INTO dbo.Parcels (ParcelId, PointId, PointCode, BoxSize, PackValuePln, Insurance, PackPaid, PackPriceGrosze,
    RecipientCompanyName, RecipientPhone, SenderCompanyName, SenderEmail, SenderPhone, SenderStreet, SenderBuilding, SenderCity, SenderPostCode,
    IdempotencyKey, RequestHash, LabelToken)
SELECT ParcelId, @PointId, 'X', 'M', 0, 0, 0, 1390, N'F', '1', N'F', N'a@b.pl', '1', N'S', N'1', N'C', '00-000', NEWID(), @Hash, @Token FROM @Numbers;
SET IDENTITY_INSERT dbo.Parcels OFF;
IF (SELECT COUNT(*) FROM dbo.Parcels p JOIN @Numbers n ON n.ParcelId = p.ParcelId AND n.Expected = p.ParcelNumber) <> 3
    THROW 51036, 'T8 parcel numbers with check digit (also large IDs, no overflow)', 1;
PRINT 'ok  T8 parcel numbers: check digit, large IDs';

-- sp_GetParcel: the saved parcel by its number, nothing for an unknown number
CREATE TABLE #Parcel (ParcelNumber CHAR(13) COLLATE DATABASE_DEFAULT, PointId INT, PointCode VARCHAR(15) COLLATE DATABASE_DEFAULT,
    PointCity NVARCHAR(50) COLLATE DATABASE_DEFAULT, PointZipCode CHAR(6) COLLATE DATABASE_DEFAULT, PointStreet NVARCHAR(60) COLLATE DATABASE_DEFAULT, PointBuilding NVARCHAR(20) COLLATE DATABASE_DEFAULT,
    BoxSize CHAR(1) COLLATE DATABASE_DEFAULT, PackValuePln INT, CodAmountGrosze INT, Insurance BIT, PackPriceGrosze INT,
    RecipientFirstName NVARCHAR(50) COLLATE DATABASE_DEFAULT, RecipientLastName NVARCHAR(50) COLLATE DATABASE_DEFAULT, RecipientCompanyName NVARCHAR(100) COLLATE DATABASE_DEFAULT, RecipientPhone VARCHAR(20) COLLATE DATABASE_DEFAULT,
    RecipientStreet NVARCHAR(60) COLLATE DATABASE_DEFAULT, RecipientBuilding NVARCHAR(20) COLLATE DATABASE_DEFAULT, RecipientFlat NVARCHAR(20) COLLATE DATABASE_DEFAULT, RecipientCity NVARCHAR(50) COLLATE DATABASE_DEFAULT, RecipientPostCode VARCHAR(10) COLLATE DATABASE_DEFAULT,
    SenderFirstName NVARCHAR(50) COLLATE DATABASE_DEFAULT, SenderLastName NVARCHAR(50) COLLATE DATABASE_DEFAULT, SenderCompanyName NVARCHAR(100) COLLATE DATABASE_DEFAULT, SenderPhone VARCHAR(20) COLLATE DATABASE_DEFAULT,
    SenderStreet NVARCHAR(60) COLLATE DATABASE_DEFAULT, SenderBuilding NVARCHAR(20) COLLATE DATABASE_DEFAULT, SenderFlat NVARCHAR(20) COLLATE DATABASE_DEFAULT, SenderCity NVARCHAR(50) COLLATE DATABASE_DEFAULT, SenderPostCode VARCHAR(10) COLLATE DATABASE_DEFAULT,
    SenderOrders NVARCHAR(100) COLLATE DATABASE_DEFAULT, CreatedAt DATETIME2(3));
INSERT INTO #Parcel EXEC dbo.sp_GetParcel @ParcelNumber = @ParcelNumber, @LabelToken = @Token;
IF NOT EXISTS (SELECT 1 FROM #Parcel WHERE ParcelNumber = @ParcelNumber AND PointId = @PointId AND PackPriceGrosze = 1390
        AND PointCity = N'Warszawa')
    THROW 51047, 'T8b sp_GetParcel should return the saved parcel', 1;
DELETE FROM #Parcel;
INSERT INTO #Parcel EXEC dbo.sp_GetParcel @ParcelNumber = 'PA00000000000', @LabelToken = @Token;
IF EXISTS (SELECT 1 FROM #Parcel) THROW 51048, 'T8b sp_GetParcel: unknown number → no row', 1;
DECLARE @Wrong CHAR(22) = LOWER(@Token);
INSERT INTO #Parcel EXEC dbo.sp_GetParcel @ParcelNumber = @ParcelNumber, @LabelToken = @Wrong;
INSERT INTO #Parcel EXEC dbo.sp_GetParcel @ParcelNumber = @ParcelNumber, @LabelToken = '';
INSERT INTO #Parcel EXEC dbo.sp_GetParcel @ParcelNumber = @ParcelNumber, @LabelToken = NULL;
IF EXISTS (SELECT 1 FROM #Parcel) THROW 51049, 'T8c sp_GetParcel: wrong token (also in other case), empty or NULL → no row', 1;
PRINT 'ok  T8c sp_GetParcel: only with the right token';

-- idempotency: the same key + data → the first parcel and token; other data → 2; nothing new is saved
DECLARE @First CHAR(13), @FirstToken CHAR(22), @Again CHAR(13), @AgainToken CHAR(22), @Hash2 BINARY(32) = HASHBYTES('SHA2_256', 'request 2');
SET @Key = NEWID();
SELECT TOP (1) @Code = PointCode FROM dbo.Points WHERE City = N'Kraków';
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
    @PointCode = @Code, @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ParcelNumber = @First OUTPUT, @LabelToken = @FirstToken OUTPUT;
IF @rc <> 0 OR @First IS NULL OR @FirstToken <> @Token COLLATE Latin1_General_100_BIN2 THROW 51050, 'T9 a new key saves a parcel with the given token', 1;
SET @m = (SELECT COUNT(*) FROM dbo.Parcels);
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = 'another-token-22-chars',
    @PointCode = @Code, @BoxSize = 'S', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1190,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ParcelNumber = @Again OUTPUT, @LabelToken = @AgainToken OUTPUT;
IF @rc <> 0 OR @Again <> @First OR @AgainToken <> @FirstToken COLLATE Latin1_General_100_BIN2 THROW 51051, 'T9 the same key + data should return the first parcel and token', 1;
EXEC @rc = dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash2, @NewLabelToken = 'another-token-22-chars',
    @PointCode = @Code, @BoxSize = 'L', @PackValuePln = 0, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1690,
    @RecipientCompanyName = N'Firma', @RecipientPhone = '500600700',
    @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '500600701',
    @SenderStreet = N'Polna', @SenderBuilding = N'1', @SenderCity = N'Kraków', @SenderPostCode = '30-001',
    @ParcelNumber = @Again OUTPUT, @LabelToken = @AgainToken OUTPUT;
IF @rc <> 2 OR @Again IS NOT NULL OR @AgainToken IS NOT NULL THROW 51052, 'T9 the same key + other data should return 2 and no parcel or token', 1;
IF (SELECT COUNT(*) FROM dbo.Parcels) <> @m THROW 51053, 'T9 a repeated key must not save anything', 1;
PRINT 'ok  T9 idempotency key: same data = the first parcel, other data = 2';
PRINT 'ok  T8b sp_GetParcel: known number → the parcel, unknown → no row';

ROLLBACK TRANSACTION;

/* ---- expected errors: each in its own transaction – with XACT_ABORT ON an error dooms the transaction ---- */
DECLARE @Err INT;

-- the DB itself enforces COD -> transfer description 
SET @Err = 0;
BEGIN TRANSACTION;
BEGIN TRY
    INSERT INTO dbo.Points (PointId, PointCode, PointType, City, CashOnDelivery) VALUES (900009, 'ZZ-900009-A1-09', 'PPP', N'Sopot', 1);
    DECLARE @C VARCHAR(15) = 'ZZ-900009-A1-09';
    SET @Key = NEWID();
    EXEC dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
        @PointCode = @C, @BoxSize = 'M', @PackValuePln = 10, @CodAmountGrosze = 2310, @TransferDescription = N'',
        @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1390,
        @RecipientCompanyName = N'Firma', @RecipientPhone = '1',
        @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '1',
        @SenderStreet = N'S', @SenderBuilding = N'1', @SenderCity = N'C', @SenderPostCode = '00-000';
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;
IF @Err <> 547 THROW 51037, 'T14 COD without transfer description should be rejected by a CHECK (547)', 1;
PRINT 'ok  T14 CHECK: COD needs a transfer description';

-- ... and the name rule : no first + last name and no company name
SET @Err = 0;
BEGIN TRANSACTION;
BEGIN TRY
    INSERT INTO dbo.Points (PointId, PointCode, PointType, City) VALUES (900009, 'ZZ-900009-A1-09', 'PPP', N'Sopot');
    SET @C = 'ZZ-900009-A1-09';
    SET @Key = NEWID();
    EXEC dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
        @PointCode = @C, @BoxSize = 'M', @PackValuePln = 10, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1390,
        @RecipientFirstName = N'Jan', @RecipientPhone = '1',  -- first name only
        @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '1',
        @SenderStreet = N'S', @SenderBuilding = N'1', @SenderCity = N'C', @SenderPostCode = '00-000';
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;
IF @Err <> 547 THROW 51038, 'T15 recipient without a full name or company should be rejected by a CHECK (547)', 1;
PRINT 'ok  T15 CHECK: first + last name or company name';

-- required columns must not be empty strings either
SET @Err = 0;
BEGIN TRANSACTION;
BEGIN TRY
    INSERT INTO dbo.Points (PointId, PointCode, PointType, City) VALUES (900009, 'ZZ-900009-A1-09', 'PPP', N'Sopot');
    SET @C = 'ZZ-900009-A1-09';
    SET @Key = NEWID();
    EXEC dbo.sp_SaveParcel @IdempotencyKey = @Key, @RequestHash = @Hash, @NewLabelToken = @Token,
        @PointCode = @C, @BoxSize = 'M', @PackValuePln = 10, @Insurance = 0, @PackPaid = 0, @PackPriceGrosze = 1390,
        @RecipientCompanyName = N'Firma', @RecipientPhone = '1',
        @SenderCompanyName = N'Firma', @SenderEmail = N'a@b.pl', @SenderPhone = '1',
        @SenderStreet = N'', @SenderBuilding = N'1', @SenderCity = N'C', @SenderPostCode = '00-000';
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK;
IF @Err <> 547 THROW 51046, 'T16 an empty sender street should be rejected by a CHECK (547)', 1;
PRINT 'ok  T16 CHECK: required fields not empty';

PRINT 'ALL TESTS PASSED (changes rolled back)';
