using System.Globalization;
using System.Text;
using Paczka.Contracts;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Points.Core;

/// <summary>
/// Points matching a typed text: every word must occur in the code, town, street, number or postcode.
/// Case and Polish letters do not matter ("lodz" finds "Łódź") – people type without them, unlike the exact city filter.
/// Order: points of a town whose name starts with the first word, then the list's own order.
/// </summary>
public sealed class SearchPointsQuery(PointsCatalog catalog) : IHandler
{
    public const int MinLength = 3;
    public const int MaxLength = 100;
    public const int MaxResults = 20;

    public async Task<IReadOnlyList<Point>> HandleAsync(string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(text);
        var query = Fold(text.Trim());
        if (query.Length < MinLength)
        {
            return [];
        }
        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var data = await catalog.GetAsync(ct).ConfigureAwait(false);
        return [.. data.SearchEntries
            .Where(e => words.All(w => e.Text.Contains(w, StringComparison.Ordinal)))
            .OrderBy(e => e.Text.StartsWith(words[0], StringComparison.Ordinal) ? 0 : 1) // stable: keeps the list's order
            .Take(MaxResults)
            .Select(e => e.Point)];
    }

    /// <summary>The text a point is found by, the town first.</summary>
    internal static string SearchText(Point p) =>
        Fold($"{p.City} {p.StreetName} {p.BuildingNumber} {p.ZipCode} {p.PointCode}");

    /// <summary>Lower case without accents; "ł" has no accent to remove, so it is replaced by hand.</summary>
    private static string Fold(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                var lower = char.ToLowerInvariant(c);
                result.Append(lower == 'ł' ? 'l' : lower);
            }
        }
        return result.ToString();
    }
}
