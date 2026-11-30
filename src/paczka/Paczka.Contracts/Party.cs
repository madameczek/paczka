using System.ComponentModel.DataAnnotations;
using System.Text;

namespace Paczka.Contracts;

/// <summary>
/// Sender or recipient – same fields (arch §1.1); the two types differ only in which fields are required.
/// All rules are field-level attributes, so Minimal API validation reports <b>all</b> errors at once.
/// </summary>
public interface IParty
{
    string? FirstName { get; }
    string? LastName { get; }
    string? CompanyName { get; }
    string? Email { get; }
    string? PhoneNumber { get; }
    string? StreetName { get; }
    string? BuildingNumber { get; }
    string? FlatNumber { get; }
    string? City { get; }
    string? PostCode { get; }

    /// <summary>First + last name, or a company name (API codes 105 / 117).</summary>
    bool HasName =>
        !string.IsNullOrWhiteSpace(CompanyName)
        || (!string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName));
}

/// <summary>Recipient: name (or company) and phone required; e-mail and address optional (E5c–d).</summary>
public sealed record RecipientParty : IParty
{
    [StringLength(50, ErrorMessage = ValidationMessages.TooLong), NameOrCompanyRequired]
    public string? FirstName { get; init; }

    [StringLength(50, ErrorMessage = ValidationMessages.TooLong)]
    public string? LastName { get; init; }

    [StringLength(100, ErrorMessage = ValidationMessages.TooLong)]
    public string? CompanyName { get; init; }

    /// <summary>Format checked by us; the API does not check it (V2).</summary>
    [StringLength(254, ErrorMessage = ValidationMessages.TooLong), EmailAddress(ErrorMessage = ValidationMessages.Email)]
    public string? Email { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(20, ErrorMessage = ValidationMessages.TooLong), RegularExpression(ValidationPatterns.Phone, ErrorMessage = ValidationPatterns.PhoneMessage)]
    public string? PhoneNumber { get; init; }

    [StringLength(60, ErrorMessage = ValidationMessages.TooLong)]
    public string? StreetName { get; init; }

    [StringLength(20, ErrorMessage = ValidationMessages.TooLong)]
    public string? BuildingNumber { get; init; }

    [StringLength(20, ErrorMessage = ValidationMessages.TooLong)]
    public string? FlatNumber { get; init; }

    [StringLength(50, ErrorMessage = ValidationMessages.TooLong)]
    public string? City { get; init; }

    [RegularExpression(ValidationPatterns.PostCode, ErrorMessage = ValidationPatterns.PostCodeMessage)]
    public string? PostCode { get; init; }

    private bool PrintMembers(StringBuilder builder) => PartyText.Print(builder, City);
}

/// <summary>Sender: name (or company), phone, e-mail and the full address required (E6a–g).</summary>
public sealed record SenderParty : IParty
{
    [StringLength(50, ErrorMessage = ValidationMessages.TooLong), NameOrCompanyRequired]
    public string? FirstName { get; init; }

    [StringLength(50, ErrorMessage = ValidationMessages.TooLong)]
    public string? LastName { get; init; }

    [StringLength(100, ErrorMessage = ValidationMessages.TooLong)]
    public string? CompanyName { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(254, ErrorMessage = ValidationMessages.TooLong), EmailAddress(ErrorMessage = ValidationMessages.Email)]
    public string? Email { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(20, ErrorMessage = ValidationMessages.TooLong), RegularExpression(ValidationPatterns.Phone, ErrorMessage = ValidationPatterns.PhoneMessage)]
    public string? PhoneNumber { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(60, ErrorMessage = ValidationMessages.TooLong)]
    public string? StreetName { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(20, ErrorMessage = ValidationMessages.TooLong)]
    public string? BuildingNumber { get; init; }

    [StringLength(20, ErrorMessage = ValidationMessages.TooLong)]
    public string? FlatNumber { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(50, ErrorMessage = ValidationMessages.TooLong)]
    public string? City { get; init; }

    /// <summary>Format checked by us; the API checks only the recipient's (V2a).</summary>
    [Required(ErrorMessage = ValidationMessages.Required), RegularExpression(ValidationPatterns.PostCode, ErrorMessage = ValidationPatterns.PostCodeMessage)]
    public string? PostCode { get; init; }

    private bool PrintMembers(StringBuilder builder) => PartyText.Print(builder, City);
}

/// <summary>
/// Personal data stays out of <c>ToString()</c> – a logged or asserted request never leaks names, e-mails or
/// phones (D24). Only the town is shown.
/// </summary>
internal static class PartyText
{
    public static bool Print(StringBuilder builder, string? city)
    {
        builder.Append("City = ").Append(city).Append(", personal data hidden");
        return true;
    }
}

/// <summary>
/// Validation messages of the DTO attributes. Always set explicitly: ASP.NET Core localizes only explicit
/// messages. The English text is also the resource key of the translations (D28).
/// Placeholders: <c>{0}</c> = field name, <c>{1}</c> = limit.
/// </summary>
public static class ValidationMessages
{
    public const string Required = "Required.";
    public const string TooLong = "At most {1} characters.";
    public const string Email = "Incorrect e-mail address.";
    public const string OutOfRange = "Value out of range.";
    public const string UnknownValue = "Unknown value.";
    public const string NameOrCompany = "First and last name or company name is required.";
    public const string TransferDescriptionWithCod = "Transfer description is required with cash on delivery.";
    public const string MaxTwoDecimals = "At most 2 decimal places.";
}

/// <summary>Regular expressions and messages shared by the DTO attributes and the server-side validators.</summary>
public static class ValidationPatterns
{
    public const string PostCode = @"^[0-9]{2}-[0-9]{3}$";  // [0-9], not \d: \d also matches non-ASCII digits
    public const string PostCodeMessage = "Postcode must have the format 00-000.";

    /// <summary>Lenient like the API: digits, spaces, dashes, optional leading <c>+</c>; letters rejected (E7a, E7f–g).</summary>
    public const string Phone = @"^\+?[0-9][0-9 \-]{5,18}$";
    public const string PhoneMessage = "Incorrect phone number.";
}
