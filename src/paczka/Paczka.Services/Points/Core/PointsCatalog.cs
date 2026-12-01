using System.Collections.Frozen;
using System.ComponentModel;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Hybrid;
using Paczka.Contracts;

namespace Paczka.Services.Points.Core;

/// <summary>Reads all points – one method per stored procedure (D22): <c>sp_GetPoints</c> without a city.</summary>
public interface IPointsStore
{
    Task<IReadOnlyList<Point>> GetAllAsync(CancellationToken ct);
}

/// <summary>
/// The whole points list with lookups. Immutable, so <see cref="HybridCache"/> keeps one
/// instance in memory instead of deserializing a copy for every request.
/// </summary>
[ImmutableObject(true)]
public sealed class PointsData
{
    [JsonConstructor]
    public PointsData(IReadOnlyList<Point> points)
    {
        Points = points;
        ByCode = points
            .GroupBy(p => p.PointCode, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var byCity = points.GroupBy(p => p.City, CityComparer.Instance).ToList();
        ByCity = byCity.ToFrozenDictionary(g => g.Key, g => (IReadOnlyList<Point>)[.. g], CityComparer.Instance);
        Cities = [.. byCity
            .Select(g => g.GroupBy(p => p.City, StringComparer.Ordinal).MaxBy(s => s.Count())!.Key)
            .Order(CityComparer.Instance)];
        SearchEntries = [.. points.Select(p => (p, SearchPointsQuery.SearchText(p)))];
    }

    public IReadOnlyList<Point> Points { get; }

    [JsonIgnore]
    public FrozenDictionary<string, Point> ByCode { get; }

    [JsonIgnore]
    public FrozenDictionary<string, IReadOnlyList<Point>> ByCity { get; }

    [JsonIgnore]
    public IReadOnlyList<string> Cities { get; }

    /// <summary>Each point with the text <see cref="SearchPointsQuery"/> looks in.</summary>
    [JsonIgnore]
    public IReadOnlyList<(Point Point, string Text)> SearchEntries { get; }
}

/// <summary>
/// Points loaded once and kept for <see cref="CacheTime"/> (D25): points change only through an import (sqlcmd),
/// which the app cannot notice – new data shows within 5 minutes without a restart.
/// </summary>
public sealed class PointsCatalog(IPointsStore store, HybridCache cache)
{
    public static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(5);

    internal const string CacheKey = "points:all";

    private static readonly HybridCacheEntryOptions Options = new() { Expiration = CacheTime, LocalCacheExpiration = CacheTime };

    public ValueTask<PointsData> GetAsync(CancellationToken ct) =>
        cache.GetOrCreateAsync(
            CacheKey,
            store,
            static async (s, token) => new PointsData(await s.GetAllAsync(token).ConfigureAwait(false)),
            Options,
            cancellationToken: ct);
}
