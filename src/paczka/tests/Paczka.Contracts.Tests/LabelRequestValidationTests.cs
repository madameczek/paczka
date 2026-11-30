using System.ComponentModel.DataAnnotations;
using Paczka.Contracts;
using Paczka.Tests.Common;

namespace Paczka.Contracts.Tests;

/// <summary>
/// DataAnnotations on the DTOs = our stricter rules (UI / REST, D25).
/// Business error codes are checked later by the server-side validator (error-case table, D29).
/// </summary>
public sealed class LabelRequestValidationTests
{
    /// <summary>
    /// Field-level validation of the request and both parties in one pass – what Minimal API model
    /// validation does. There are no object-level rules (<c>IValidatableObject</c>), which the real pipelines
    /// would run only after all field checks pass.
    /// </summary>
    private static IReadOnlyList<string> InvalidMembers(LabelRequest request)
    {
        typeof(LabelRequest).Should().NotBeAssignableTo<IValidatableObject>();
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        foreach (var (party, prefix) in new (object?, string)[] { (request.Sender, "Sender."), (request.Recipient, "Recipient.") })
        {
            if (party is null)
            {
                continue;
            }
            var partyResults = new List<ValidationResult>();
            Validator.TryValidateObject(party, new ValidationContext(party), partyResults, validateAllProperties: true);
            results.AddRange(partyResults.Select(r => new ValidationResult(r.ErrorMessage, [.. r.MemberNames.Select(m => prefix + m)])));
        }
        return [.. results.SelectMany(r => r.MemberNames).Distinct()];
    }

    [Fact]
    public void Validate_ErrorsInSeveralGroups_AllReportedAtOnce()
    {
        var request = Valid with
        {
            Recipient = Valid.Recipient with { PhoneNumber = "abc" },
            Sender = Valid.Sender with { Email = null, FirstName = null, CompanyName = null },
            CashOnDeliveryAmount = 10m,
        };

        InvalidMembers(request).Should().BeEquivalentTo(
            "Recipient.PhoneNumber", "Sender.Email", "Sender.FirstName", nameof(LabelRequest.TransferDescription));
    }

    private static LabelRequest Valid => TestData.SampleLabelRequest();

    [Fact]
    public void Validate_WorkingSampleRequest_NoErrors() => InvalidMembers(Valid).Should().BeEmpty();

    public static TheoryData<string, Func<LabelRequest, LabelRequest>, string> InvalidCases => new()
    {
        { "E3 empty PointCode", r => r with { PointCode = "" }, nameof(LabelRequest.PointCode) },
        { "E5a recipient without any name", r => r with { Recipient = r.Recipient with { FirstName = null, LastName = null } }, "Recipient.FirstName" },
        { "E5b recipient phone empty", r => r with { Recipient = r.Recipient with { PhoneNumber = "" } }, "Recipient.PhoneNumber" },
        { "E6b sender phone empty", r => r with { Sender = r.Sender with { PhoneNumber = null } }, "Sender.PhoneNumber" },
        { "E6c sender e-mail empty", r => r with { Sender = r.Sender with { Email = "" } }, "Sender.Email" },
        { "E6d sender street empty", r => r with { Sender = r.Sender with { StreetName = " " } }, "Sender.StreetName" },
        { "E6e sender building empty", r => r with { Sender = r.Sender with { BuildingNumber = null } }, "Sender.BuildingNumber" },
        { "E6f sender city empty", r => r with { Sender = r.Sender with { City = null } }, "Sender.City" },
        { "E6g sender postcode empty", r => r with { Sender = r.Sender with { PostCode = null } }, "Sender.PostCode" },
        { "E7a recipient phone letters", r => r with { Recipient = r.Recipient with { PhoneNumber = "abc" } }, "Recipient.PhoneNumber" },
        { "E7b recipient postcode 0404", r => r with { Recipient = r.Recipient with { PostCode = "0404" } }, "Recipient.PostCode" },
        { "E7c recipient e-mail x (stricter)", r => r with { Recipient = r.Recipient with { Email = "x" } }, "Recipient.Email" },
        { "E7e sender postcode 0062 (stricter)", r => r with { Sender = r.Sender with { PostCode = "0062" } }, "Sender.PostCode" },
        { "E8 COD without transfer description", r => r with { CashOnDeliveryAmount = 23.10m }, nameof(LabelRequest.TransferDescription) },
        { "E8h COD zero", r => r with { CashOnDeliveryAmount = 0m, TransferDescription = "x" }, nameof(LabelRequest.CashOnDeliveryAmount) },
        { "E8i COD above 9 999.99", r => r with { CashOnDeliveryAmount = 10_000m, TransferDescription = "x" }, nameof(LabelRequest.CashOnDeliveryAmount) },
        { "E9b PackValue negative", r => r with { PackValue = -1 }, nameof(LabelRequest.PackValue) },
        { "E4c unknown box size (stricter)", r => r with { BoxSize = (BoxSize)5 }, nameof(LabelRequest.BoxSize) },
    };

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Validate_OneFieldWrong_ReportsThatField(string caseName, Func<LabelRequest, LabelRequest> change, string member)
    {
        _ = caseName;
        InvalidMembers(change(Valid)).Should().Contain(member);
    }

    public static TheoryData<string, Func<LabelRequest, LabelRequest>> ValidCases => new()
    {
        { "recipient company only", r => r with { Recipient = r.Recipient with { FirstName = null, LastName = null, CompanyName = "Firma" } } },
        { "E5c recipient e-mail empty", r => r with { Recipient = r.Recipient with { Email = null } } },
        { "E5d recipient address empty", r => r with { Recipient = r.Recipient with { StreetName = null, BuildingNumber = null, City = null, PostCode = null } } },
        { "E7f phone with +48", r => r with { Recipient = r.Recipient with { PhoneNumber = "+48500600700" } } },
        { "E7g phone with spaces", r => r with { Recipient = r.Recipient with { PhoneNumber = "500 600 700" } } },
        { "COD with description", r => r with { CashOnDeliveryAmount = 9_999.99m, TransferDescription = "Zamówienie 1" } },
    };

    [Theory]
    [MemberData(nameof(ValidCases))]
    public void Validate_AllowedVariant_NoErrors(string caseName, Func<LabelRequest, LabelRequest> change)
    {
        _ = caseName;
        InvalidMembers(change(Valid)).Should().BeEmpty();
    }
}
