using System.Globalization;

namespace Paczka.Blazor.Core;

public static class Amounts
{
    /// <summary>
    /// An amount typed by a person: "10.50" and "10,50" both mean 10.5, spaces ignored; "1,000" / "1.000" is ambiguous
    /// (thousand or one?) and rejected. Empty → true and null; not a plain number → false.
    /// </summary>
    public static bool TryParse(string? text, out decimal? amount)
    {
        amount = null;
        var value = string.Concat((text ?? "").Where(c => !char.IsWhiteSpace(c))).Replace(',', '.');
        if (value.Length == 0)
        {
            return true;
        }
        var parts = value.TrimStart('-').Split('.');
        var plain = parts.Length <= 2 && parts.All(p => p.Length > 0 && p.All(char.IsAsciiDigit)) && value.LastIndexOf('-') <= 0;
        var ambiguous = parts is [{ Length: <= 3 }, { Length: 3 }];
        if (!plain || ambiguous || !decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }
        amount = number;
        return true;
    }
}
