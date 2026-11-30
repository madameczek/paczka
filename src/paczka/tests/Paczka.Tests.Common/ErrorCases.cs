using Paczka.Contracts;

namespace Paczka.Tests.Common;

/// <summary>One error case: the sample request + one change + the expected answer.</summary>
/// <param name="Id">Case id (E3, E5a …).</param>
/// <param name="Change">What was changed against the sample request.</param>
/// <param name="Apply">The change, applied to <see cref="TestData.SampleLabelRequest"/>.</param>
/// <param name="Code">Expected code (<c>null</c> = accepted).</param>
/// <param name="Message">Expected message (<c>null</c> = accepted).</param>
/// <param name="StricterRestRejects">Our DTO rules (REST / UI) reject this with 400.</param>
public sealed record ErrorCase(
    string Id, string Change, Func<LabelRequest, LabelRequest> Apply, string? Code, string? Message, bool StricterRestRejects = false)
{
    public LabelRequest Request() => Apply(TestData.SampleLabelRequest());

    public override string ToString() => $"{Id}: {Change} → {Code ?? "accepted"}";
}

/// <summary>
/// The error-case table (D29): errors that a <see cref="LabelRequest"/> can express, shared by the validator
/// and REST tests. Codes and messages are written out here, not taken from the code under test.
/// </summary>
public static class ErrorCases
{
    public static IReadOnlyList<ErrorCase> All { get; } =
    [
        new("E3", "PointCode empty", r => r with { PointCode = "" }, "POINT_REQUIRED", "The pick-up point is required.", StricterRestRejects: true),
        new("E4a", "BoxSize S", r => r with { BoxSize = BoxSize.S }, null, null),
        new("E4b", "BoxSize L", r => r with { BoxSize = BoxSize.L }, null, null),
        new("E5a", "recipient first + last + company name empty",
            r => r with { Recipient = r.Recipient with { FirstName = "", LastName = "", CompanyName = "" } },
            "RECIPIENT_NAME_REQUIRED", "The recipient needs a first and last name or a company name.", StricterRestRejects: false /* see RestNameRuleGap */),
        new("E5b", "recipient phone empty", r => r with { Recipient = r.Recipient with { PhoneNumber = "" } },
            "RECIPIENT_PHONE_REQUIRED", "The recipient phone number is required.", StricterRestRejects: true),
        new("E5c", "recipient e-mail empty", r => r with { Recipient = r.Recipient with { Email = "" } }, null, null),
        new("E5d", "recipient street, building, city, postcode empty",
            r => r with { Recipient = r.Recipient with { StreetName = "", BuildingNumber = "", City = "", PostCode = "" } }, null, null),
        new("E6a", "sender first + last + company name empty",
            r => r with { Sender = r.Sender with { FirstName = "", LastName = "", CompanyName = "" } },
            "SENDER_NAME_REQUIRED", "The sender needs a first and last name or a company name.", StricterRestRejects: false /* see RestNameRuleGap */),
        new("E6b", "sender phone empty", r => r with { Sender = r.Sender with { PhoneNumber = "" } },
            "SENDER_PHONE_REQUIRED", "The sender phone number is required.", StricterRestRejects: true),
        new("E6c", "sender e-mail empty", r => r with { Sender = r.Sender with { Email = "" } },
            "SENDER_EMAIL_REQUIRED", "The sender e-mail is required.", StricterRestRejects: true),
        new("E6d", "sender street, building, city, postcode empty",
            r => r with { Sender = r.Sender with { StreetName = "", BuildingNumber = "", City = "", PostCode = "" } },
            "SENDER_STREET_REQUIRED", "The sender street is required.", StricterRestRejects: true),
        new("E6e", "sender building empty", r => r with { Sender = r.Sender with { BuildingNumber = "" } },
            "SENDER_BUILDING_REQUIRED", "The sender building number is required.", StricterRestRejects: true),
        new("E6f", "sender city empty", r => r with { Sender = r.Sender with { City = "" } },
            "SENDER_CITY_REQUIRED", "The sender city is required.", StricterRestRejects: true),
        new("E6g", "sender postcode empty", r => r with { Sender = r.Sender with { PostCode = "" } },
            "SENDER_POSTCODE_REQUIRED", "The sender postcode is required.", StricterRestRejects: true),
        new("E7a", "recipient phone abc", r => r with { Recipient = r.Recipient with { PhoneNumber = "abc" } },
            "RECIPIENT_PHONE_INVALID", "The recipient phone number is not valid.", StricterRestRejects: true),
        new("E7b", "recipient postcode 0404", r => r with { Recipient = r.Recipient with { PostCode = "0404" } },
            "RECIPIENT_POSTCODE_INVALID", "The recipient postcode is not valid.", StricterRestRejects: true),
        new("E7c", "recipient e-mail x", r => r with { Recipient = r.Recipient with { Email = "x" } }, null, null, StricterRestRejects: true),
        new("E7d", "sender e-mail x", r => r with { Sender = r.Sender with { Email = "x" } }, null, null, StricterRestRejects: true),
        new("E7e", "sender postcode 0062", r => r with { Sender = r.Sender with { PostCode = "0062" } }, null, null, StricterRestRejects: true),
        new("E7f", "recipient phone +48500600700", r => r with { Recipient = r.Recipient with { PhoneNumber = "+48500600700" } }, null, null),
        new("E7g", "recipient phone 500 600 700", r => r with { Recipient = r.Recipient with { PhoneNumber = "500 600 700" } }, null, null),
        new("E8d", "COD 23.10 PLN without transfer description", r => r with { CashOnDeliveryAmount = 23.10m },
            "TRANSFER_DESCRIPTION_REQUIRED", "Cash on delivery needs a transfer description.", StricterRestRejects: true),
        new("E8h", "COD 0", r => r with { CashOnDeliveryAmount = 0m, TransferDescription = "x" },
            "COD_AMOUNT_ZERO", "The cash on delivery amount must not be zero.", StricterRestRejects: true),
        new("E8i", "COD 10 000 PLN (7 digits in grosze)", r => r with { CashOnDeliveryAmount = 10_000m, TransferDescription = "x" },
            "COD_AMOUNT_INVALID", "The cash on delivery amount is not valid.", StricterRestRejects: true),
        new("E9b", "PackValue -1", r => r with { PackValue = -1 }, "DECLARED_VALUE_INVALID", "The declared value is not valid.", StricterRestRejects: true),
    ];

    /// <summary>
    /// .NET 10 Minimal-API validation runs <c>[NameOrCompanyRequired]</c> without the party as its context, so on
    /// REST a missing name is not part of the 400; the command answers with the business code instead (422).
    /// The DataAnnotations validator does run it (Contracts tests).
    /// </summary>
    public static IReadOnlyList<string> RestNameRuleGap { get; } = ["E5a", "E6a"];

    public static ErrorCase Get(string id) => All.Single(c => c.Id == id);

    /// <summary>Case ids for xUnit theories (strings serialize; the cases are looked up with <see cref="Get"/>).</summary>
    public static IEnumerable<string> Ids(Func<ErrorCase, bool>? filter = null) => All.Where(filter ?? (_ => true)).Select(c => c.Id);
}
