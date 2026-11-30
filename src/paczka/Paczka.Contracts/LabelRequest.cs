using System.ComponentModel.DataAnnotations;

namespace Paczka.Contracts;

/// <summary>Box size; dimensions, weight limit and price are in SizeCards (Services).</summary>
public enum BoxSize { S, M, L }

/// <summary>
/// Label request. Required fields and formats plus stricter checks
/// (e-mail format, both postcodes, only S/M/L). Every rule is a field-level attribute, so all errors are
/// reported at once. Server-side the API error codes come from FluentValidation (D25).
/// </summary>
public sealed record LabelRequest
{
    public const decimal MaxCashOnDeliveryAmount = 9_999.99m;

    [Required(ErrorMessage = ValidationMessages.Required), StringLength(15, ErrorMessage = ValidationMessages.TooLong)]
    public required string PointCode { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required)]
    public required SenderParty Sender { get; init; }

    [Required(ErrorMessage = ValidationMessages.Required)]
    public required RecipientParty Recipient { get; init; }

    /// <summary>Only S / M / L.</summary>
    [Required(ErrorMessage = ValidationMessages.Required), EnumDataType(typeof(BoxSize), ErrorMessage = ValidationMessages.UnknownValue)]
    public BoxSize BoxSize { get; init; } = BoxSize.M;

    /// <summary>Declared value in PLN; stored as whole PLN, rounded up (D24). Explicit [Required] with its own message.</summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    [Range(typeof(decimal), "0", "999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = ValidationMessages.OutOfRange)]
    public decimal PackValue { get; init; }

    /// <summary>COD amount in PLN; <c>null</c> = no COD. Stored as integer grosze.</summary>
    [Range(typeof(decimal), "0.01", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = ValidationMessages.OutOfRange)]
    [MaxTwoDecimals]
    public decimal? CashOnDeliveryAmount { get; init; }

    [StringLength(100, ErrorMessage = ValidationMessages.TooLong), RequiredWithCashOnDelivery]
    public string? TransferDescription { get; init; }

    /// <summary>Explicit [Required] with its own message.</summary>
    [Required(ErrorMessage = ValidationMessages.Required)]
    public bool Insurance { get; init; }

    /// <summary>Sender's own reference.</summary>
    [StringLength(100, ErrorMessage = ValidationMessages.TooLong)]
    public string? OrderReference { get; init; }
}
