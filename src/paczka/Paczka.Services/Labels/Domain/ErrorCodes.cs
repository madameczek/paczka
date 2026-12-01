namespace Paczka.Services.Labels.Domain;

/// <summary>Business error codes with their messages, used by the validator and the tests.</summary>
public static class ErrorCodes
{
    public const string RecipientPhoneRequired = "RECIPIENT_PHONE_REQUIRED";
    public const string PointRequired = "POINT_REQUIRED";
    public const string RecipientNameRequired = "RECIPIENT_NAME_REQUIRED";
    public const string SenderEmailRequired = "SENDER_EMAIL_REQUIRED";
    public const string SenderPhoneRequired = "SENDER_PHONE_REQUIRED";
    public const string SenderCityRequired = "SENDER_CITY_REQUIRED";
    public const string SenderStreetRequired = "SENDER_STREET_REQUIRED";
    public const string SenderBuildingRequired = "SENDER_BUILDING_REQUIRED";
    public const string SenderPostCodeRequired = "SENDER_POSTCODE_REQUIRED";
    public const string SenderNameRequired = "SENDER_NAME_REQUIRED";
    public const string TransferDescriptionRequired = "TRANSFER_DESCRIPTION_REQUIRED";
    public const string CodAmountInvalid = "COD_AMOUNT_INVALID";
    public const string RecipientPhoneInvalid = "RECIPIENT_PHONE_INVALID";
    public const string DeclaredValueInvalid = "DECLARED_VALUE_INVALID";
    public const string RecipientPostCodeInvalid = "RECIPIENT_POSTCODE_INVALID";
    public const string CodAmountZero = "COD_AMOUNT_ZERO";
    public const string PointNotFound = "POINT_NOT_FOUND";
    public const string CodNotAvailable = "COD_NOT_AVAILABLE";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";

    /// <summary>A value longer than its database column.</summary>
    public const string FieldTooLong = "TOO_LONG";

    private static readonly Dictionary<string, string> Messages = new(StringComparer.Ordinal)
    {
        [RecipientPhoneRequired] = "The recipient phone number is required.",
        [PointRequired] = "The pick-up point is required.",
        [RecipientNameRequired] = "The recipient needs a first and last name or a company name.",
        [SenderEmailRequired] = "The sender e-mail is required.",
        [SenderPhoneRequired] = "The sender phone number is required.",
        [SenderCityRequired] = "The sender city is required.",
        [SenderStreetRequired] = "The sender street is required.",
        [SenderBuildingRequired] = "The sender building number is required.",
        [SenderPostCodeRequired] = "The sender postcode is required.",
        [SenderNameRequired] = "The sender needs a first and last name or a company name.",
        [TransferDescriptionRequired] = "Cash on delivery needs a transfer description.",
        [CodAmountInvalid] = "The cash on delivery amount is not valid.",
        [RecipientPhoneInvalid] = "The recipient phone number is not valid.",
        [DeclaredValueInvalid] = "The declared value is not valid.",
        [RecipientPostCodeInvalid] = "The recipient postcode is not valid.",
        [CodAmountZero] = "The cash on delivery amount must not be zero.",
        [PointNotFound] = "The pick-up point does not exist.",
        [CodNotAvailable] = "The pick-up point does not offer cash on delivery.",
        [IdempotencyKeyReused] = "The idempotency key was already used for a different request.",
    };

    /// <summary>The message for a code.</summary>
    public static string MessageFor(string code) =>
        Messages.TryGetValue(code, out var message) ? message : throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown error code.");

    public static IReadOnlyCollection<string> All => Messages.Keys;
}
