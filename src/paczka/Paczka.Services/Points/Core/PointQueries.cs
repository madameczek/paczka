using Paczka.Contracts;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Points.Core;

/// <summary>All points, or the points of one city (case-insensitive, Polish rules); unknown city → empty list.</summary>
public sealed class GetPointsQuery(PointsCatalog catalog) : IHandler
{
    public async Task<IReadOnlyList<Point>> HandleAsync(string? city, CancellationToken ct)
    {
        var data = await catalog.GetAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(city))
        {
            return data.Points;
        }
        return data.ByCity.TryGetValue(city.Trim(), out var points) ? points : [];
    }
}

/// <summary>One point by code (case-insensitive) – the "point entered manually" (A7); <c>null</c> if unknown.</summary>
public sealed class GetPointQuery(PointsCatalog catalog) : IHandler
{
    public async Task<Point?> HandleAsync(string pointCode, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pointCode);
        var data = await catalog.GetAsync(ct).ConfigureAwait(false);
        return data.ByCode.GetValueOrDefault(pointCode.Trim());
    }
}

/// <summary>Distinct cities, sorted pl-PL; case variants shown once in their most common spelling.</summary>
public sealed class GetCitiesQuery(PointsCatalog catalog) : IHandler
{
    public async Task<IReadOnlyList<string>> HandleAsync(CancellationToken ct) =>
        (await catalog.GetAsync(ct).ConfigureAwait(false)).Cities;
}
