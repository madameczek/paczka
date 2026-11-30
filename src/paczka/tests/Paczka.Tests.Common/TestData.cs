using Paczka.Contracts;

namespace Paczka.Tests.Common;

/// <summary>Test data builders.</summary>
public static class TestData
{
    public static RecipientParty SampleRecipient() => new()
    {
        Email = "odbiorca.test@example.com",
        FirstName = "Jan",
        LastName = "Testowy",
        StreetName = "Międzyborska",
        BuildingNumber = "48",
        City = "Warszawa",
        PostCode = "04-041",
        PhoneNumber = "500600700",
    };

    public static SenderParty SampleSender() => new()
    {
        Email = "nadawca.test@example.com",
        FirstName = "Anna",
        LastName = "Nadawcza",
        CompanyName = "Test Sp. z o.o.",
        StreetName = "Marszałkowska",
        BuildingNumber = "1",
        City = "Warszawa",
        PostCode = "00-624",
        PhoneNumber = "500600701",
    };

    /// <summary>A valid request.</summary>
    public static LabelRequest SampleLabelRequest() => new()
    {
        PointCode = "ZZ-900001",
        Sender = SampleSender(),
        Recipient = SampleRecipient(),
        BoxSize = BoxSize.M,
        PackValue = 100,
        OrderReference = "TEST-ORDER-1",
    };

    public static Point Point(string code, string city, int pointId = 900001) => new()
    {
        PointCode = code,
        PointId = pointId,
        City = city,
        Available = true,
    };
}
