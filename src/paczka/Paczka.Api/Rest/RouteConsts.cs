namespace Paczka.Api.Rest;

/// <summary>REST routes in one place (D26). <c>/api/v1</c>: REST can evolve without breaking clients.</summary>
internal static class RouteConsts
{
    public const string Base = "/api/v1";
    public const string Points = "points";
    public const string PointSearch = "points/search";
    public const string PointByCode = "points/{pointCode}";
    public const string Cities = "cities";
    public const string Labels = "labels";
    public const string LabelByNumber = "labels/{parcelNumber}";
}

/// <summary>One endpoint group; implementations are found by scanning (src/paczka/CLAUDE.md).</summary>
internal interface IApiEndpoint
{
    void Map(IEndpointRouteBuilder api);
}

internal static class ApiEndpointExtensions
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup(RouteConsts.Base).RequireCors(Program.CorsPolicy);
        foreach (var type in typeof(IApiEndpoint).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IApiEndpoint).IsAssignableFrom(t))
                     .OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            ((IApiEndpoint)Activator.CreateInstance(type)!).Map(api);
        }
        return app;
    }
}
