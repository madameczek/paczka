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

    [Theory]
    [InlineData("lodz", "LD-1")]                 // without Polish letters
    [InlineData("ŁÓDŹ", "LD-1")]
    [InlineData("  ws-3 ", "WS-3")]              // by code
    [InlineData("decka 12", "ZS-1")]             // words in any field, parts of words
    [InlineData("12 zakopane", "ZS-1")]          // any order
    [InlineData("34-500", "ZS-1")]               // postcode
    public async Task SearchPointsQuery_EveryWordMatches_Found(string text, string code)
    {
        _store.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            TestData.Point("WS-3", "Warszawa", 3),
            TestData.Point("LD-1", "Łódź", 4),
            TestData.Point("ZS-1", "Zakopane", 5) with { StreetName = "Sądecka", BuildingNumber = "12", ZipCode = "34-500" },
        ]);

        (await new SearchPointsQuery(Catalog).HandleAsync(text, Ct)).Select(p => p.PointCode).Should().Equal(code);
    }

    [Theory]
    [InlineData("wa")]
    [InlineData("warszawa lodz")]                // one word matches, the other does not
    [InlineData("%%%")]
    public async Task SearchPointsQuery_TooShortOrNoMatch_Empty(string text) =>
        (await new SearchPointsQuery(Catalog).HandleAsync(text, Ct)).Should().BeEmpty();

    [Fact]
    public async Task SearchPointsQuery_TownStartingWithTheText_ComesFirst()
    {
        _store.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            TestData.Point("KR-1", "Kraków", 1) with { StreetName = "Warszawska" },
            TestData.Point("WS-1", "Warszawa", 2),
        ]);

        (await new SearchPointsQuery(Catalog).HandleAsync("warszaw", Ct)).Select(p => p.PointCode).Should().Equal("WS-1", "KR-1");
    }

    [Fact]
    public async Task SearchPointsQuery_ManyMatches_AtMostTwenty()
    {
        _store.GetAllAsync(Arg.Any<CancellationToken>()).Returns([.. Enumerable.Range(1, 30).Select(i => TestData.Point($"WS-{i}", "Warszawa", i))]);

        (await new SearchPointsQuery(Catalog).HandleAsync("warszawa", Ct)).Should().HaveCount(SearchPointsQuery.MaxResults);
    }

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
