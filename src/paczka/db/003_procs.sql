-- Stored procedures. Runs in the project database. CREATE OR ALTER – can be run more than once.
--   sp_GetPoints  – all points or the points of one city (REST, SQL tests)
--   sp_SaveParcel – save a label request, return the parcel number (REST label calls)
--   sp_GetParcel  – a saved parcel by its number
SET NOCOUNT ON;
-- stored with each procedure: sp_SaveParcel writes a table with an index on a computed column
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ------------------------------------------------------------------------------------------------------------
   sp_GetPoints – all points (@City NULL) or the points of one city (case-insensitive, Polish rules).
   The services load all points once and cache them; @City is used by the SQL tests and ad-hoc queries.
   ------------------------------------------------------------------------------------------------------------ */
CREATE OR ALTER PROCEDURE dbo.sp_GetPoints
    @City NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PointId, PointCode, City, District, Province, ZipCode, StreetName, BuildingNumber,
           Latitude, Longitude, OpeningHours, Location, CashOnDelivery, Available
    FROM dbo.Points
    WHERE @City IS NULL OR City = TRIM(@City)
    ORDER BY City, PointId;
END;
GO

/* ------------------------------------------------------------------------------------------------------------
   sp_SaveParcel – saves a label request; the parcel number is a computed column.
   Resolves the point by PointCode (case-insensitive) to fill PointId.
   Text parameters are NVARCHAR(4000): a parameter as wide as its column would cut a longer value silently
   ('ZZ-900001-A1-01XYZ' would become a valid code); now the INSERT fails with error 2628 instead.
   Return value: 0 = saved (or saved before, see below); 1 = unknown PointCode; 2 = @IdempotencyKey already used for
   other data; 3 = the point does not offer cash on delivery. 1 to 3 are business outcomes, not SQL errors.
   A repeated @IdempotencyKey with the same @RequestHash saves nothing and returns the first parcel and its token.
   Validation of the fields is done by the services (FluentValidation); the table's CHECK
   constraints are the last line of defence.
   ------------------------------------------------------------------------------------------------------------ */
CREATE OR ALTER PROCEDURE dbo.sp_SaveParcel
    @IdempotencyKey         UNIQUEIDENTIFIER,
    @RequestHash            BINARY(32),
    @NewLabelToken          CHAR(22),
    @PointCode        NVARCHAR(4000),
    @BoxSize                CHAR(1),
    @PackValuePln           INT,
    @CodAmountGrosze        INT = NULL,
    @TransferDescription    NVARCHAR(4000) = NULL,
    @Insurance              BIT,
    @PackPaid               BIT,
    @PackPriceGrosze        INT,
    @RecipientFirstName     NVARCHAR(4000) = NULL,
    @RecipientLastName      NVARCHAR(4000) = NULL,
    @RecipientCompanyName   NVARCHAR(4000) = NULL,
    @RecipientEmail         NVARCHAR(4000) = NULL,
    @RecipientPhone         NVARCHAR(4000),
    @RecipientStreet        NVARCHAR(4000) = NULL,
    @RecipientBuilding      NVARCHAR(4000) = NULL,
    @RecipientFlat          NVARCHAR(4000) = NULL,
    @RecipientCity          NVARCHAR(4000) = NULL,
    @RecipientPostCode      NVARCHAR(4000) = NULL,
    @SenderFirstName        NVARCHAR(4000) = NULL,
    @SenderLastName         NVARCHAR(4000) = NULL,
    @SenderCompanyName      NVARCHAR(4000) = NULL,
    @SenderEmail            NVARCHAR(4000),
    @SenderPhone            NVARCHAR(4000),
    @SenderStreet           NVARCHAR(4000),
    @SenderBuilding         NVARCHAR(4000),
    @SenderFlat             NVARCHAR(4000) = NULL,
    @SenderCity             NVARCHAR(4000),
    @SenderPostCode         NVARCHAR(4000),
    @SenderOrders           NVARCHAR(4000) = NULL,
    @ParcelNumber               CHAR(13) = NULL OUTPUT,
    @PointId         INT = NULL OUTPUT,
    @ResolvedPointCode VARCHAR(15) = NULL OUTPUT,
    @LabelToken             CHAR(22) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- OUTPUT parameters arrive with the caller's value: reset them, or a stale @PointId would skip the unknown-point check
    SELECT @ParcelNumber = NULL, @PointId = NULL, @ResolvedPointCode = NULL, @LabelToken = NULL;

    DECLARE @FirstHash BINARY(32);
    SELECT @ParcelNumber = ParcelNumber, @PointId = PointId, @ResolvedPointCode = PointCode, @LabelToken = LabelToken, @FirstHash = RequestHash
    FROM dbo.Parcels
    WHERE IdempotencyKey = @IdempotencyKey;
    IF @FirstHash IS NOT NULL
        GOTO AlreadySaved;

    DECLARE @CodOffered BIT;
    IF LEN(TRIM(@PointCode)) BETWEEN 1 AND 15
        SELECT @PointId = PointId, @ResolvedPointCode = PointCode, @CodOffered = CashOnDelivery
        FROM dbo.Points
        WHERE PointCode = CAST(TRIM(@PointCode) AS VARCHAR(15));

    IF @PointId IS NULL
        RETURN 1;  -- unknown PointCode

    IF @CodAmountGrosze IS NOT NULL AND @CodOffered = 0
    BEGIN
        SELECT @PointId = NULL, @ResolvedPointCode = NULL;
        RETURN 3;  -- no cash on delivery at this point
    END;

    DECLARE @Saved TABLE (ParcelNumber CHAR(13) NOT NULL);

    BEGIN TRY
    INSERT INTO dbo.Parcels
        (PointId, PointCode, BoxSize, PackValuePln, CodAmountGrosze, TransferDescription,
         Insurance, PackPaid, PackPriceGrosze,
         RecipientFirstName, RecipientLastName, RecipientCompanyName, RecipientEmail, RecipientPhone,
         RecipientStreet, RecipientBuilding, RecipientFlat, RecipientCity, RecipientPostCode,
         SenderFirstName, SenderLastName, SenderCompanyName, SenderEmail, SenderPhone,
         SenderStreet, SenderBuilding, SenderFlat, SenderCity, SenderPostCode, SenderOrders,
         IdempotencyKey, RequestHash, LabelToken)
    OUTPUT inserted.ParcelNumber INTO @Saved (ParcelNumber)  -- the new row's own number: safe under concurrent calls
    VALUES
        (@PointId, @ResolvedPointCode, @BoxSize, @PackValuePln, @CodAmountGrosze, NULLIF(@TransferDescription, N''),
         @Insurance, @PackPaid, @PackPriceGrosze,
         NULLIF(@RecipientFirstName, N''), NULLIF(@RecipientLastName, N''), NULLIF(@RecipientCompanyName, N''), NULLIF(@RecipientEmail, N''), @RecipientPhone,
         NULLIF(@RecipientStreet, N''), NULLIF(@RecipientBuilding, N''), NULLIF(@RecipientFlat, N''), NULLIF(@RecipientCity, N''), NULLIF(@RecipientPostCode, ''),
         NULLIF(@SenderFirstName, N''), NULLIF(@SenderLastName, N''), NULLIF(@SenderCompanyName, N''), @SenderEmail, @SenderPhone,
         @SenderStreet, @SenderBuilding, NULLIF(@SenderFlat, N''), @SenderCity, @SenderPostCode, NULLIF(@SenderOrders, N''),
         @IdempotencyKey, @RequestHash, @NewLabelToken);
    END TRY
    BEGIN CATCH
        -- two calls with the same key at the same moment: the unique index lets one in, the other returns that parcel
        IF ERROR_NUMBER() NOT IN (2601, 2627)
            THROW;
        SELECT @ParcelNumber = ParcelNumber, @PointId = PointId, @ResolvedPointCode = PointCode, @LabelToken = LabelToken, @FirstHash = RequestHash
        FROM dbo.Parcels
        WHERE IdempotencyKey = @IdempotencyKey;
        IF @FirstHash IS NULL
            THROW;  -- another unique index
    END CATCH;
    IF @FirstHash IS NOT NULL
        GOTO AlreadySaved;

    SELECT @ParcelNumber = ParcelNumber, @LabelToken = @NewLabelToken FROM @Saved;
    RETURN 0;

AlreadySaved:
    IF @FirstHash = @RequestHash
        RETURN 0;
    SELECT @ParcelNumber = NULL, @PointId = NULL, @ResolvedPointCode = NULL, @LabelToken = NULL;
    RETURN 2;
END;
GO

/* ------------------------------------------------------------------------------------------------------------
   sp_GetParcel – added for REST GET /api/v1/labels/{parcelNumber}: a saved parcel by its number, so a label can be
   fetched again without creating a new parcel. Returns all the label needs (personal data too), with the point's
   address. Empty result = unknown number or wrong token.
   ------------------------------------------------------------------------------------------------------------ */
CREATE OR ALTER PROCEDURE dbo.sp_GetParcel
    @ParcelNumber VARCHAR(13),
    @LabelToken VARCHAR(22)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.ParcelNumber, p.PointId, p.PointCode,
           o.City AS PointCity, o.ZipCode AS PointZipCode, o.StreetName AS PointStreet, o.BuildingNumber AS PointBuilding,
           p.BoxSize, p.PackValuePln, p.CodAmountGrosze, p.Insurance, p.PackPriceGrosze,
           p.RecipientFirstName, p.RecipientLastName, p.RecipientCompanyName, p.RecipientPhone,
           p.RecipientStreet, p.RecipientBuilding, p.RecipientFlat, p.RecipientCity, p.RecipientPostCode,
           p.SenderFirstName, p.SenderLastName, p.SenderCompanyName, p.SenderPhone,
           p.SenderStreet, p.SenderBuilding, p.SenderFlat, p.SenderCity, p.SenderPostCode, p.SenderOrders,
           p.CreatedAt
    FROM dbo.Parcels p
    JOIN dbo.Points o ON o.PointId = p.PointId
    WHERE p.ParcelNumber = @ParcelNumber AND p.LabelToken = @LabelToken;  -- unique index UX_Parcels_ParcelNumber
END;
GO
