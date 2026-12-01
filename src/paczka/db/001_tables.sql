-- Tables Points, Parcels (arch §3.1, D13, D14). Runs in the project database.
-- Can be run more than once: each table is created only if it does not exist (no data is ever dropped).
-- Limit: a changed column or constraint is NOT applied to an existing table - that needs a migration
-- (FluentMigrator runner noted as optional, arch §3.2).
SET NOCOUNT ON;
-- required for the index on the computed column ParcelNumber - set here, not left to the client (plain sqlcmd has QUOTED_IDENTIFIER OFF)
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* Points – the pick-up points, imported from an existing table.
   PointType is kept for the import only; every point is PPP. */
IF OBJECT_ID(N'dbo.Points', N'U') IS NULL
CREATE TABLE dbo.Points
(
    PointId             INT             NOT NULL CONSTRAINT PK_Points PRIMARY KEY,           -- point number
    PointCode VARCHAR(15)     NOT NULL CONSTRAINT UQ_Points_PointCode UNIQUE, -- e.g. ZZ-900001
    PointType       CHAR(3)         NOT NULL CONSTRAINT DF_Points_PointType DEFAULT ('PPP') CONSTRAINT CK_Points_PointType CHECK (PointType = 'PPP'),
    City            NVARCHAR(50)    NOT NULL,
    District        NVARCHAR(50)    NULL,
    Province        NVARCHAR(30)    NULL,
    ZipCode         CHAR(6)         NULL CONSTRAINT CK_Points_ZipCode CHECK (ZipCode LIKE '[0-9][0-9]-[0-9][0-9][0-9]'),
    StreetName      NVARCHAR(60)    NULL,
    BuildingNumber  NVARCHAR(20)    NULL,  -- one column
    Latitude        DECIMAL(9, 7)   NULL,
    Longitude       DECIMAL(10, 7)  NULL,
    OpeningHours    NVARCHAR(100)   NULL,
    Location        NVARCHAR(250)   NULL,
    CashOnDelivery  BIT             NOT NULL CONSTRAINT DF_Points_CashOnDelivery DEFAULT (0),
    Available       BIT             NOT NULL CONSTRAINT DF_Points_Available DEFAULT (1),
    ImportedAt      DATETIME2(0)    NOT NULL CONSTRAINT DF_Points_ImportedAt DEFAULT (SYSUTCDATETIME())
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Points_City' AND object_id = OBJECT_ID(N'dbo.Points'))
    CREATE INDEX IX_Points_City ON dbo.Points (City);
GO

/* Parcels – what sp_SaveParcel saves: one row per label request (a record of what was sent, not a customer record).
   Money columns carry the unit in the name – both PLN and grosze are used. */
IF OBJECT_ID(N'dbo.Parcels', N'U') IS NULL
CREATE TABLE dbo.Parcels
(
    ParcelId        INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Parcels PRIMARY KEY,
    -- PA + 10 digits (the id) + GS1 mod-10 check digit: from the right the digits count x3, x1, x3, ...
    -- Persisted + unique: the rule lives in one place (the form is also checked in ParcelNumberFormat.cs).
    ParcelNumber    AS CAST('PA' + RIGHT('0000000000' + CAST(ParcelId AS VARCHAR(10)), 10) + CAST((10 - (
                        3 * (ParcelId % 10 + ParcelId / 100 % 10 + ParcelId / 10000 % 10 + ParcelId / 1000000 % 10 + ParcelId / 100000000 % 10)
                        + ParcelId / 10 % 10 + ParcelId / 1000 % 10 + ParcelId / 100000 % 10 + ParcelId / 10000000 % 10 + ParcelId / 1000000000 % 10
                    ) % 10) % 10 AS CHAR(1)) AS CHAR(13)) PERSISTED NOT NULL,
    PointId  INT             NOT NULL CONSTRAINT FK_Parcels_Points FOREIGN KEY REFERENCES dbo.Points (PointId),
    PointCode VARCHAR(15)     NOT NULL,
    BoxSize         CHAR(1)         NOT NULL CONSTRAINT CK_Parcels_BoxSize CHECK (BoxSize IN ('S', 'M', 'L')),
    PackValuePln    INT             NOT NULL CONSTRAINT CK_Parcels_PackValuePln CHECK (PackValuePln >= 0),
    CodAmountGrosze INT             NULL CONSTRAINT CK_Parcels_CodAmountGrosze CHECK (CodAmountGrosze BETWEEN 1 AND 999999),
    TransferDescription NVARCHAR(100) NULL,
    Insurance       BIT             NOT NULL,
    PackPaid        BIT             NOT NULL,
    PackPriceGrosze INT             NOT NULL CONSTRAINT CK_Parcels_PackPriceGrosze CHECK (PackPriceGrosze > 0),

    RecipientFirstName      NVARCHAR(50)  NULL,
    RecipientLastName       NVARCHAR(50)  NULL,
    RecipientCompanyName    NVARCHAR(100) NULL,
    RecipientEmail          NVARCHAR(254) NULL,
    RecipientPhone          VARCHAR(20)   NOT NULL,
    RecipientStreet         NVARCHAR(60)  NULL,
    RecipientBuilding       NVARCHAR(20)  NULL,
    RecipientFlat           NVARCHAR(20)  NULL,
    RecipientCity           NVARCHAR(50)  NULL,
    RecipientPostCode       VARCHAR(10)   NULL,  -- format checked by the services, not here (see sender)

    SenderFirstName         NVARCHAR(50)  NULL,
    SenderLastName          NVARCHAR(50)  NULL,
    SenderCompanyName       NVARCHAR(100) NULL,
    SenderEmail             NVARCHAR(254) NOT NULL,
    SenderPhone             VARCHAR(20)   NOT NULL,
    SenderStreet            NVARCHAR(60)  NOT NULL,
    SenderBuilding          NVARCHAR(20)  NOT NULL,
    SenderFlat              NVARCHAR(20)  NULL,
    SenderCity              NVARCHAR(50)  NOT NULL,
    SenderPostCode          VARCHAR(10)   NOT NULL,  -- VARCHAR(10), not CHAR(6): the format is checked by the API
    SenderOrders            NVARCHAR(100) NULL,

    -- duplicate protection: the caller's key (unique index below) and the SHA-256 of the request it was first used for
    IdempotencyKey  UNIQUEIDENTIFIER NOT NULL,
    RequestHash     BINARY(32)      NOT NULL,
    -- the secret that opens the label; binary collation: case-sensitive
    LabelToken      CHAR(22) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT CK_Parcels_LabelToken CHECK (LEN(LabelToken) = 22),

    CreatedAt       DATETIME2(3)    NOT NULL CONSTRAINT DF_Parcels_CreatedAt DEFAULT (SYSUTCDATETIME()),

    -- A CHECK rejects only FALSE, not UNKNOWN: LEN(NULL) > 0 is UNKNOWN, so every text is wrapped in ISNULL.
    -- COD amount needs a transfer description – enforced by the DB too
    CONSTRAINT CK_Parcels_CodNeedsDescription CHECK (CodAmountGrosze IS NULL OR LEN(ISNULL(TransferDescription, N'')) > 0),
    -- first + last name or company name
    CONSTRAINT CK_Parcels_RecipientName CHECK (LEN(ISNULL(RecipientCompanyName, N'')) > 0
        OR (LEN(ISNULL(RecipientFirstName, N'')) > 0 AND LEN(ISNULL(RecipientLastName, N'')) > 0)),
    CONSTRAINT CK_Parcels_SenderName CHECK (LEN(ISNULL(SenderCompanyName, N'')) > 0
        OR (LEN(ISNULL(SenderFirstName, N'')) > 0 AND LEN(ISNULL(SenderLastName, N'')) > 0)),
    -- NOT NULL is not enough: required fields must not be empty either
    CONSTRAINT CK_Parcels_RequiredNotEmpty CHECK (LEN(PointCode) > 0 AND LEN(RecipientPhone) > 0 AND LEN(SenderEmail) > 0
        AND LEN(SenderPhone) > 0 AND LEN(SenderStreet) > 0 AND LEN(SenderBuilding) > 0 AND LEN(SenderCity) > 0 AND LEN(SenderPostCode) > 0)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Parcels_ParcelNumber' AND object_id = OBJECT_ID(N'dbo.Parcels'))
    CREATE UNIQUE INDEX UX_Parcels_ParcelNumber ON dbo.Parcels (ParcelNumber);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Parcels_IdempotencyKey' AND object_id = OBJECT_ID(N'dbo.Parcels'))
    CREATE UNIQUE INDEX UX_Parcels_IdempotencyKey ON dbo.Parcels (IdempotencyKey);
GO
