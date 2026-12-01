using Paczka.Contracts;

namespace Paczka.Blazor.Core;

/// <summary>A problem with one form field (path like <c>sender.email</c>) or with the whole form (null).</summary>
public sealed record FieldError(string? Field, Message Message);

/// <summary>Answers of POST /labels and messages of the contract attributes → form fields and text keys.</summary>
public static class ApiErrors
{
    /// <summary>API error code (422) → form field + text key.</summary>
    private static readonly Dictionary<string, (string? Field, string Key)> Codes = new()
    {
        ["RECIPIENT_PHONE_REQUIRED"] = ("recipient.phoneNumber", Key.ErrorRecipientPhoneRequired),
        ["POINT_REQUIRED"] = ("pointCode", Key.ErrorPointRequired),
        ["RECIPIENT_NAME_REQUIRED"] = ("recipient.firstName", Key.ErrorRecipientName),
        ["SENDER_EMAIL_REQUIRED"] = ("sender.email", Key.ErrorSenderEmail),
        ["SENDER_PHONE_REQUIRED"] = ("sender.phoneNumber", Key.ErrorSenderPhone),
        ["SENDER_CITY_REQUIRED"] = ("sender.city", Key.ErrorSenderCity),
        ["SENDER_STREET_REQUIRED"] = ("sender.streetName", Key.ErrorSenderStreet),
        ["SENDER_BUILDING_REQUIRED"] = ("sender.buildingNumber", Key.ErrorSenderBuilding),
        ["SENDER_POSTCODE_REQUIRED"] = ("sender.postCode", Key.ErrorSenderPostCode),
        ["SENDER_NAME_REQUIRED"] = ("sender.firstName", Key.ErrorSenderName),
        ["TRANSFER_DESCRIPTION_REQUIRED"] = ("transferDescription", Key.ErrorTransferDescription),
        ["COD_AMOUNT_INVALID"] = ("cashOnDeliveryAmount", Key.ErrorCodInvalid),
        ["RECIPIENT_PHONE_INVALID"] = ("recipient.phoneNumber", Key.ErrorPhone),
        ["DECLARED_VALUE_INVALID"] = ("packValue", Key.ErrorPackValue),
        ["RECIPIENT_POSTCODE_INVALID"] = ("recipient.postCode", Key.ErrorPostCode),
        ["COD_AMOUNT_ZERO"] = ("cashOnDeliveryAmount", Key.ErrorCodZero),
        ["POINT_NOT_FOUND"] = ("pointCode", Key.ErrorUnknownPoint),
        ["COD_NOT_AVAILABLE"] = ("cashOnDeliveryAmount", Key.ErrorCodUnavailable),
        ["IDEMPOTENCY_KEY_REUSED"] = (null, Key.ErrorKeyReused),
    };

    private static readonly Dictionary<string, string> Messages = new()
    {
        [ValidationMessages.Required] = Key.ErrorRequired,
        [ValidationMessages.Email] = Key.ErrorEmail,
        [ValidationMessages.OutOfRange] = Key.ErrorRange,
        [ValidationMessages.UnknownValue] = Key.ErrorUnknownValue,
        [ValidationMessages.MaxTwoDecimals] = Key.ErrorDecimals,
        [ValidationPatterns.PhoneMessage] = Key.ErrorPhone,
        [ValidationPatterns.PostCodeMessage] = Key.ErrorPostCode,
        [ValidationMessages.NameOrCompany] = Key.ErrorNameOrCompany,
        [ValidationMessages.TransferDescriptionWithCod] = Key.ErrorTransferDescription,
    };

    // "At most {1} characters." arrives formatted, e.g. "At most 50 characters."
    private static readonly string[] TooLong = ValidationMessages.TooLong.Split("{1}");

    /// <summary>English message of a contract attribute (from the API or run here) → text key.</summary>
    public static Message ToMessage(string text)
    {
        if (text.StartsWith(TooLong[0], StringComparison.Ordinal) && text.EndsWith(TooLong[1], StringComparison.Ordinal))
        {
            return new(Key.ErrorTooLong, "max", text[TooLong[0].Length..^TooLong[1].Length]);
        }
        return Messages.TryGetValue(text, out var key) ? new(key) : new(Key.ErrorRaw, "text", text);
    }

    /// <summary><c>Sender.Email</c> (C# path) → <c>sender.email</c> (form path).</summary>
    public static string ToPath(string member) =>
        string.Join('.', member.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));

    public static IReadOnlyList<FieldError> From(ApiException e)
    {
        if (e is { Status: 400, Problem.Errors: { } errors })
        {
            return [.. errors.SelectMany(x => x.Value.Select(m => new FieldError(ToPath(x.Key), ToMessage(m))))];
        }
        if (e is { Status: 422, Problem.Code: { } code })
        {
            return Codes.TryGetValue(code, out var known)
                ? [new(known.Field, new(known.Key))]
                : [new(null, new(Key.ErrorUnknownCode, "code", code))];
        }
        return [new(null, new(e.Status switch
        {
            0 => Key.ErrorNoConnection,
            429 => Key.ErrorTooManyRequests,
            503 => Key.ErrorDatabase,
            _ => Key.ErrorGeneral,
        }))];
    }
}
