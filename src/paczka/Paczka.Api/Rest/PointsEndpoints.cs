using Microsoft.AspNetCore.Http.HttpResults;
using Paczka.Contracts;
using Paczka.Services.Points.Core;

namespace Paczka.Api.Rest;

/// <summary>Points, one point, cities – read from the cached list (D25).</summary>
internal sealed class PointsEndpoints : IApiEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet(RouteConsts.Points, async Task<Ok<IReadOnlyList<Point>>> (string? city, GetPointsQuery query, CancellationToken ct) =>
                TypedResults.Ok(await query.HandleAsync(city, ct)))
            .WithName("GetPoints")
            .WithTags("Points")
            .WithSummary("Pickup points, all or of one city")
            .WithDescription("City match is case-insensitive with Polish rules (\"warszawa\" = \"Warszawa\", \"Lodz\" ≠ \"Łódź\"). Unknown city → empty list.");

        api.MapGet(RouteConsts.PointByCode, async Task<Results<Ok<Point>, NotFound>> (string pointCode, GetPointQuery query, CancellationToken ct) =>
                await query.HandleAsync(pointCode, ct) is { } point ? TypedResults.Ok(point) : TypedResults.NotFound())
            .WithName("GetPoint")
            .WithTags("Points")
            .WithSummary("One pickup point by its code")
            .WithDescription("For a point code entered manually; case-insensitive (e.g. ZZ-900001).");

        api.MapGet(RouteConsts.Cities, async Task<Ok<IReadOnlyList<string>>> (GetCitiesQuery query, CancellationToken ct) =>
                TypedResults.Ok(await query.HandleAsync(ct)))
            .WithName("GetCities")
            .WithTags("Points")
            .WithSummary("Cities that have points, sorted in Polish alphabetical order");
    }
}
