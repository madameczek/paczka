using Paczka.Services.Labels.Core;

namespace Paczka.Tests.Common;

/// <summary>Made-up saved parcels.</summary>
public static class StoredParcels
{
    public const string Token = "AbcdefghijklmnopqrstuV";
    public static readonly Guid Key = new("5f0c2f5e-3a1b-4a57-9a53-0d7f4ad3c9a1");

    public static StoredParcel Sample() => new()
    {
        ParcelNumber = "PA00000010016",
        PointId = 900001,
        PointCode = "ZZ-900001",
        PointCity = "Łódź",
        PointZipCode = "90-001",
        PointStreet = "Żółta",
        PointBuilding = "7A",
        BoxSize = "M",
        PackValuePln = 100,
        CodAmountGrosze = 4550,
        Insurance = true,
        PackPriceGrosze = 1390,
        RecipientFirstName = "Świętosława",
        RecipientLastName = "Gżegżółka",
        RecipientPhone = "500600700",
        RecipientStreet = "Międzyborska",
        RecipientBuilding = "48",
        RecipientFlat = "3",
        RecipientCity = "Warszawa",
        RecipientPostCode = "04-041",
        SenderFirstName = "Anna",
        SenderLastName = "Nadawcza",
        SenderCompanyName = "Test Sp. z o.o.",
        SenderPhone = "500600701",
        SenderStreet = "Marszałkowska",
        SenderBuilding = "1",
        SenderCity = "Kraków",
        SenderPostCode = "30-001",
        SenderOrders = "TEST-ORDER-1",
        CreatedAt = new DateTime(2026, 11, 30, 23, 30, 0, DateTimeKind.Unspecified), // UTC = 1 December in Poland
    };

    /// <summary>Every text as long as its database column allows, in wide letters and without spaces.</summary>
    public static StoredParcel Longest() => Sample() with
    {
        PointCode = new string('W', 15),
        PointCity = new string('W', 50),
        PointStreet = new string('W', 60),
        PointBuilding = new string('W', 20),
        PackValuePln = 999_999,
        CodAmountGrosze = 999_999,
        RecipientFirstName = new string('W', 50),
        RecipientLastName = new string('W', 50),
        RecipientCompanyName = new string('W', 100),
        RecipientPhone = "+48 500 600 700 0000",
        RecipientStreet = new string('W', 60),
        RecipientBuilding = new string('W', 20),
        RecipientFlat = new string('W', 20),
        RecipientCity = new string('W', 50),
        SenderFirstName = new string('W', 50),
        SenderLastName = new string('W', 50),
        SenderCompanyName = new string('W', 100),
        SenderPhone = "+48 500 600 700 0000",
        SenderStreet = new string('W', 60),
        SenderBuilding = new string('W', 20),
        SenderFlat = new string('W', 20),
        SenderCity = new string('W', 50),
        SenderOrders = new string('W', 100),
    };
}
