using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Paczka.Contracts;
using Paczka.Services.Points.Core;
using Paczka.Tests.Common;

namespace Paczka.Services.Tests.Points;

public sealed class PointsCatalogTests : IDisposable
{
    private readonly IPointsStore _store = Substitute.For<IPointsStore>();
    private readonly ServiceProvider _services = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider();

    private PointsCatalog Catalog => new(_store, _services.GetRequiredService<HybridCache>());

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public PointsCatalogTests() =>
        _store.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            TestData.Point("WS-1", "Warszawa", 1),
            TestData.Point("WS-2", "WARSZAWA", 2),
            TestData.Point("WS-3", "Warszawa", 3),
            TestData.Point("LD-1", "Łódź", 4),
        ]);

    [Fact]
    public async Task GetPointsQuery_CityInOtherCase_AllSpellings()
    {
        var points = await new GetPointsQuery(Catalog).HandleAsync("warszawa", Ct);

        points.Select(p => p.PointId).Should().BeEquivalentTo([1, 2, 3]);
    }

    [Fact]
    public async Task GetPointsQuery_UnknownCity_EmptyList() =>
        (await new GetPointsQuery(Catalog).HandleAsync("Nibylandia", Ct)).Should().BeEmpty();

    [Fact]
    public async Task GetPointQuery_CodeInOtherCase_Found() =>
        (await new GetPointQuery(Catalog).HandleAsync(" ws-3 ", Ct))!.PointId.Should().Be(3);

    [Fact]
    public async Task GetCitiesQuery_CaseVariants_OnceSortedPolish() =>
        (await new GetCitiesQuery(Catalog).HandleAsync(Ct)).Should().Equal("Łódź", "Warszawa");

    [Fact]
    public async Task Catalog_SeveralQueries_StoreReadOnce()
    {
        var catalog = Catalog;
        await new GetPointsQuery(catalog).HandleAsync("Warszawa", Ct);
        await new GetCitiesQuery(catalog).HandleAsync(Ct);
        await new GetPointQuery(catalog).HandleAsync("WS-1", Ct);

        await _store.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Catalog_RepeatedCalls_SameInstanceNotACopy()
    {
        // PointsData is [ImmutableObject(true)] – HybridCache must hand out the cached instance, not deserialize
        // a copy of the whole list per request (arch §3.3)
        var catalog = Catalog;

        var first = await catalog.GetAsync(Ct);
        var second = await catalog.GetAsync(Ct);

        second.Should().BeSameAs(first);
    }

    public void Dispose() => _services.Dispose();
}
