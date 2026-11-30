using System.Globalization;

namespace Paczka.Contracts;

/// <summary>
/// City matching like DB collation <c>Polish_100_CI_AS</c>: case-insensitive, accent-sensitive, pl-PL rules
/// ("warszawa" = "Warszawa", "Lodz" ≠ "Łódź"). Needs ICU – no InvariantGlobalization.
/// </summary>
public static class CityComparer
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("pl-PL");

    /// <summary>For equality, dictionaries and sorting (Polish alphabet order).</summary>
    public static StringComparer Instance { get; } = StringComparer.Create(Culture, CompareOptions.IgnoreCase);
}
