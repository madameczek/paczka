namespace Paczka.Services.Labels.Domain;

/// <summary>
/// Parcel number: <c>PA</c> + 10 digits (the parcel's id) + a GS1 mod-10 check digit, e.g. <c>PA00000010016</c>.
/// The database creates it (computed column in 001_tables.sql); this class only checks the form.
/// </summary>
public static class ParcelNumberFormat
{
    public const string Prefix = "PA";
    public const int Length = 13;

    public static bool IsValid(string? number)
    {
        if (number is not { Length: Length } || !number.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }
        var digits = number.AsSpan(Prefix.Length);
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            if (!char.IsAsciiDigit(digits[i]))
            {
                return false;
            }
            // from the right: check digit × 1, then × 3, × 1, …
            sum += (digits[i] - '0') * ((digits.Length - 1 - i) % 2 == 0 ? 1 : 3);
        }
        return sum % 10 == 0;
    }
}
