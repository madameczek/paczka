using FluentValidation;
using Paczka.Contracts;
using Paczka.Services.Labels.Domain;

namespace Paczka.Services.Labels.Core;

/// <summary>
/// Business rules (D25): <b>only the first error</b> is returned. Not checked here:
/// e-mail format, sender postcode format, recipient address. The stricter rules
/// (DataAnnotations on the DTOs) run before this on REST / in the UI only.
/// Order of the groups: point → recipient →
/// sender → COD → value; inside the sender block street comes before building, city, postcode.
/// </summary>
public sealed class CreateLabelValidator : AbstractValidator<CreateLabelCommand>
{
    public CreateLabelValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.Request.PointCode).Must(NotBlank).WithApiError(ErrorCodes.PointRequired);

        RuleFor(c => c.Request.Recipient).Must(HasName).WithApiError(ErrorCodes.RecipientNameRequired);
        RuleFor(c => c.Request.Recipient.PhoneNumber).Must(NotBlank).WithApiError(ErrorCodes.RecipientPhoneRequired);
        RuleFor(c => c.Request.Recipient.PhoneNumber).Matches(ValidationPatterns.Phone).WithApiError(ErrorCodes.RecipientPhoneInvalid);
        RuleFor(c => c.Request.Recipient.PostCode)
            .Matches(ValidationPatterns.PostCode).When(c => !string.IsNullOrWhiteSpace(c.Request.Recipient.PostCode))
            .WithApiError(ErrorCodes.RecipientPostCodeInvalid);

        RuleFor(c => c.Request.Sender).Must(HasName).WithApiError(ErrorCodes.SenderNameRequired);
        RuleFor(c => c.Request.Sender.PhoneNumber).Must(NotBlank).WithApiError(ErrorCodes.SenderPhoneRequired);
        RuleFor(c => c.Request.Sender.Email).Must(NotBlank).WithApiError(ErrorCodes.SenderEmailRequired);
        RuleFor(c => c.Request.Sender.StreetName).Must(NotBlank).WithApiError(ErrorCodes.SenderStreetRequired);
        RuleFor(c => c.Request.Sender.BuildingNumber).Must(NotBlank).WithApiError(ErrorCodes.SenderBuildingRequired);
        RuleFor(c => c.Request.Sender.City).Must(NotBlank).WithApiError(ErrorCodes.SenderCityRequired);
        RuleFor(c => c.Request.Sender.PostCode).Must(NotBlank).WithApiError(ErrorCodes.SenderPostCodeRequired);

        // COD: amount > 0 and at most 6 digits in grosze, transfer description required.
        // Bounds are checked on the decimal first – a huge value must give an error code, not overflow.
        RuleFor(c => c.Request.CashOnDeliveryAmount)
            .Must(a => a is null || a.Value != 0).WithApiError(ErrorCodes.CodAmountZero);
        RuleFor(c => c.Request.CashOnDeliveryAmount)
            .Must(a => a is null || Amounts.IsValidCod(a.Value)).WithApiError(ErrorCodes.CodAmountInvalid);
        RuleFor(c => c.Request.TransferDescription)
            .Must(NotBlank).When(c => c.Request.CashOnDeliveryAmount is not null)
            .WithApiError(ErrorCodes.TransferDescriptionRequired);

        RuleFor(c => c.Request.PackValue)
            .InclusiveBetween(0, Amounts.MaxPackValuePln).WithApiError(ErrorCodes.DeclaredValueInvalid);

        // Storage limits (column sizes, 001_tables.sql) – after the business rules;
        // without it an over-long value would fail in the database (error 2628, whose message
        // contains the value – personal data in the log).
        foreach (var (field, max, value) in LengthLimits)
        {
            RuleFor(c => value(c.Request)).MaximumLength(max)
                .OverridePropertyName(field)
                .WithErrorCode(ErrorCodes.FieldTooLong)
                .WithMessage($"{field} too long (max {max})");
        }
    }

    private static readonly (string Field, int Max, Func<LabelRequest, string?> Value)[] LengthLimits =
    [
        ("PointCode", 15, r => r.PointCode),
        ("TransferDescription", 100, r => r.TransferDescription),
        ("SenderOrders", 100, r => r.OrderReference),
        ("FirstName", 50, r => r.Recipient?.FirstName), ("LastName", 50, r => r.Recipient?.LastName),
        ("CompanyName", 100, r => r.Recipient?.CompanyName), ("EMail", 254, r => r.Recipient?.Email),
        ("PhoneNumber", 20, r => r.Recipient?.PhoneNumber), ("StreetName", 60, r => r.Recipient?.StreetName),
        ("BuildingNumber", 20, r => r.Recipient?.BuildingNumber), ("FlatNumber", 20, r => r.Recipient?.FlatNumber),
        ("City", 50, r => r.Recipient?.City), ("PostCode", 10, r => r.Recipient?.PostCode),
        ("SenderFirstName", 50, r => r.Sender?.FirstName), ("SenderLastName", 50, r => r.Sender?.LastName),
        ("SenderCompanyName", 100, r => r.Sender?.CompanyName), ("SenderEMail", 254, r => r.Sender?.Email),
        ("SenderPhoneNumber", 20, r => r.Sender?.PhoneNumber), ("SenderStreetName", 60, r => r.Sender?.StreetName),
        ("SenderBuildingNumber", 20, r => r.Sender?.BuildingNumber), ("SenderFlatNumber", 20, r => r.Sender?.FlatNumber),
        ("SenderCity", 50, r => r.Sender?.City), ("SenderPostCode", 10, r => r.Sender?.PostCode),
    ];

    private static bool NotBlank(string? value) => !string.IsNullOrWhiteSpace(value);

    private static bool HasName(IParty? party) => party is { HasName: true };
}

internal static class ApiErrorExtensions
{
    /// <summary>Error code and its message from <see cref="ErrorCodes"/>.</summary>
    public static IRuleBuilderOptions<T, TProperty> WithApiError<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, string code) =>
        rule.WithErrorCode(code).WithMessage(ErrorCodes.MessageFor(code));
}
