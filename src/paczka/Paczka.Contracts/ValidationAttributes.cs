using System.ComponentModel.DataAnnotations;

namespace Paczka.Contracts;

/// <summary>
/// On <c>FirstName</c>: the party needs first + last name or a company name. A field-level attribute (not
/// <c>IValidatableObject</c>), so it runs together with all other field checks.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NameOrCompanyRequiredAttribute : ValidationAttribute
{
    // ErrorMessage (not the base constructor) – explicit, so it can be translated
    public NameOrCompanyRequiredAttribute() => ErrorMessage = ValidationMessages.NameOrCompany;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        validationContext.ObjectInstance is IParty { HasName: false }
            ? new ValidationResult(FormatErrorMessage(validationContext.DisplayName), Member(validationContext))
            : ValidationResult.Success;

    internal static string[]? Member(ValidationContext context) =>
        context.MemberName is { } name ? [name] : null;
}

/// <summary>An amount in PLN with at most 2 decimals – 23.105 would otherwise be rounded to grosze silently.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MaxTwoDecimalsAttribute : ValidationAttribute
{
    public MaxTwoDecimalsAttribute() => ErrorMessage = ValidationMessages.MaxTwoDecimals;

    public override bool IsValid(object? value) => value is not decimal d || HasAtMostTwoDecimals(d);

    public static bool HasAtMostTwoDecimals(decimal d) => d * 100 == decimal.Truncate(d * 100);
}

/// <summary>On <c>TransferDescription</c>: required when a COD amount is set (API code 121).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredWithCashOnDeliveryAttribute : ValidationAttribute
{
    public RequiredWithCashOnDeliveryAttribute() => ErrorMessage = ValidationMessages.TransferDescriptionWithCod;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        validationContext.ObjectInstance is LabelRequest { CashOnDeliveryAmount: not null } && string.IsNullOrWhiteSpace(value as string)
            ? new ValidationResult(FormatErrorMessage(validationContext.DisplayName), NameOrCompanyRequiredAttribute.Member(validationContext))
            : ValidationResult.Success;
}
