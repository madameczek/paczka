using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Paczka.Contracts;
using Paczka.Services.Labels.Core;
using Paczka.Services.Shared.Core;
using Paczka.Services.Points.Core;
using Paczka.Tests.Common;

namespace Paczka.Api.Tests;

/// <summary>The REST API in memory with fake stores – no DB (D22, D29).</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public IPointsStore Points { get; } = Substitute.For<IPointsStore>();
    public IParcelStore Parcels { get; } = Substitute.For<IParcelStore>();

    /// <summary>A client that sends a valid idempotency key and label token.</summary>
    public HttpClient ClientWithHeaders()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("Idempotency-Key", StoredParcels.Key.ToString());
        client.DefaultRequestHeaders.Add("Label-Token", StoredParcels.Token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Paczka", "Server=unused;Database=unused");
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPointsStore>();
            services.RemoveAll<IParcelStore>();
            services.AddSingleton(Points);
            services.AddSingleton(Parcels);
        });
    }
}

public sealed class RestApiTests : IDisposable
{
    private readonly ApiFactory _api = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public RestApiTests()
    {
        _api.Points.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            TestData.Point("ZZ-900001", "Warszawa", 900001),
            TestData.Point("WS-2", "Warszawa", 2),
            TestData.Point("KR-1", "Kraków", 3),
        ]);
        _api.Parcels.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>())
            .Returns(Result<SavedParcel>.Success(new SavedParcel("PA00000010016", StoredParcels.Token)));
        _api.Parcels.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(StoredParcels.Sample());
    }

    private HttpClient Client => _api.ClientWithHeaders();

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    [Fact]
    public async Task SearchPoints_WithoutPolishLetters_Found()
    {
        var json = Json(await Client.GetStringAsync(new Uri("/api/v1/points/search?q=krakow", UriKind.Relative), Ct));

        json.EnumerateArray().Select(p => p.GetProperty("pointCode").GetString()).Should().Equal("KR-1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=%20kr%20")]
    public async Task SearchPoints_TooShort_400(string query)
    {
        using var response = await Client.GetAsync(new Uri("/api/v1/points/search" + query, UriKind.Relative), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Json(await response.Content.ReadAsStringAsync(Ct)).GetProperty("errors").GetProperty("q").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task GetPoints_City_CamelCaseJson()
    {
        var json = Json(await Client.GetStringAsync(new Uri("/api/v1/points?city=warszawa", UriKind.Relative), Ct));

        json.GetArrayLength().Should().Be(2);
        json[0].GetProperty("pointCode").GetString().Should().Be("ZZ-900001");
        json[0].GetProperty("pointId").GetInt32().Should().Be(900001);
        json[0].TryGetProperty("pointType", out _).Should().BeFalse();
    }

    [Fact]
    public async Task GetPoints_UnknownCity_EmptyListNot404() =>
        (await Client.GetStringAsync(new Uri("/api/v1/points?city=Nibylandia", UriKind.Relative), Ct)).Should().Be("[]");

    [Fact]
    public async Task GetPoint_Known200_Unknown404()
    {
        (await Client.GetAsync(new Uri("/api/v1/points/ws-2", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync(new Uri("/api/v1/points/XX-0", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetCities_SortedPolish() =>
        (await Client.GetFromJsonAsync<string[]>(new Uri("/api/v1/cities", UriKind.Relative), Ct)).Should().Equal("Kraków", "Warszawa");

    [Fact]
    public async Task PostLabel_Valid_201SimpleObjectWithLocation()
    {
        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), TestData.SampleLabelRequest(), Ct);
        var json = Json(await response.Content.ReadAsStringAsync(Ct));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/api/v1/labels/PA00000010016");
        json.GetProperty("parcelNumber").GetString().Should().Be("PA00000010016");
        json.GetProperty("token").GetString().Should().Be(StoredParcels.Token);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        json.GetProperty("price").GetDecimal().Should().Be(13.90m);
        json.GetProperty("pointId").GetInt32().Should().Be(900001);
        Convert.FromBase64String(json.GetProperty("pdf").GetString()!).Should().StartWith("%PDF"u8.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task PostLabel_NoUsableIdempotencyKey_400NotSaved(string? key)
    {
        using var client = _api.CreateClient();
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add("Idempotency-Key", key);
        }

        var response = await client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), TestData.SampleLabelRequest(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Json(await response.Content.ReadAsStringAsync(Ct)).GetProperty("errors").TryGetProperty("Idempotency-Key", out _).Should().BeTrue();
        await _api.Parcels.DidNotReceive().SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostLabel_KeyUsedForOtherData_422()
    {
        _api.Parcels.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>())
            .Returns(Result<SavedParcel>.Failure("IDEMPOTENCY_KEY_REUSED", "The idempotency key was already used for a different request."));

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), TestData.SampleLabelRequest(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Json(await response.Content.ReadAsStringAsync(Ct)).GetProperty("code").GetString().Should().Be("IDEMPOTENCY_KEY_REUSED");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abcdefghijklmnopqrstuv")]
    public async Task GetLabel_NoOrWrongToken_404(string? token)
    {
        using var client = _api.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Add("Label-Token", token);
        }

        (await client.GetAsync(new Uri("/api/v1/labels/PA00000010016", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostLabel_SeveralFieldErrors_400WithAllOfThem()
    {
        var request = TestData.SampleLabelRequest() with
        {
            Recipient = TestData.SampleRecipient() with { PhoneNumber = "abc" },
            Sender = TestData.SampleSender() with { Email = null, PostCode = "0062" },
            CashOnDeliveryAmount = 10m,
        };

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), request, Ct);
        var errors = Json(await response.Content.ReadAsStringAsync(Ct)).GetProperty("errors");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        errors.EnumerateObject().Select(e => e.Name).Should().BeEquivalentTo(
            ["Recipient.PhoneNumber", "Sender.Email", "Sender.PostCode", "TransferDescription"]);
        await _api.Parcels.DidNotReceive().SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostLabel_UnknownBoxSize_400()
    {
        var body = JsonSerializer.Serialize(TestData.SampleLabelRequest(), JsonSerializerOptions.Web).Replace("\"boxSize\":1", "\"boxSize\":7", StringComparison.Ordinal);

        var response = await Client.PostAsync(new Uri("/api/v1/labels", UriKind.Relative), new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostLabel_UnknownPoint_422ProblemWithCode()
    {
        _api.Parcels.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>()).Returns(Result<SavedParcel>.Failure("POINT_NOT_FOUND", "The pick-up point does not exist."));

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), TestData.SampleLabelRequest(), Ct);
        var json = Json(await response.Content.ReadAsStringAsync(Ct));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        json.GetProperty("code").GetString().Should().Be("POINT_NOT_FOUND");
        json.GetProperty("detail").GetString().Should().Be("The pick-up point does not exist.");
    }

    [Fact]
    public void ErrorCases_ApiErrorsNotCaughtByOurStricterRules_OnlyTheKnownNameRuleGap() =>
        ErrorCases.Ids(c => c.Code is not null && !c.StricterRestRejects).Should().BeEquivalentTo(ErrorCases.RestNameRuleGap, "REST validates more than the API, except the name rule (422 instead of 400)");

    [Fact]
    public async Task OpenApi_Document_ServerIsTheHostOfThePage()
    {
        var servers = Json(await Client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Ct)).GetProperty("servers");

        servers.EnumerateArray().Select(s => s.GetProperty("url").GetString()).Should().Equal("/");
    }

    [Fact]
    public async Task OpenApi_Document_ListsAllRoutes()
    {
        var paths = Json(await Client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Ct)).GetProperty("paths");

        paths.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            ["/api/v1/points", "/api/v1/points/search", "/api/v1/points/{pointCode}", "/api/v1/cities", "/api/v1/labels", "/api/v1/labels/{parcelNumber}"]);
    }

    [Fact]
    public async Task Cors_ConfiguredOrigin_Allowed_OtherOrigin_NotAllowed()
    {
        using var allowed = new HttpRequestMessage(HttpMethod.Get, "/api/v1/cities") { Headers = { { "Origin", "http://localhost:4200" } } };
        using var other = new HttpRequestMessage(HttpMethod.Get, "/api/v1/cities") { Headers = { { "Origin", "https://evil.example" } } };

        (await Client.SendAsync(allowed, Ct)).Headers.Contains("Access-Control-Allow-Origin").Should().BeTrue();
        (await Client.SendAsync(other, Ct)).Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task GetLabel_Known200SameShape_Unknown404()
    {
        var known = Json(await Client.GetStringAsync(new Uri("/api/v1/labels/PA00000010016", UriKind.Relative), Ct));
        var unknown = await Client.GetAsync(new Uri("/api/v1/labels/PA00000099998", UriKind.Relative), Ct);
        var malformed = await Client.GetAsync(new Uri("/api/v1/labels/abc", UriKind.Relative), Ct);

        known.GetProperty("parcelNumber").GetString().Should().Be("PA00000010016");
        known.GetProperty("price").GetDecimal().Should().Be(13.90m);
        Convert.FromBase64String(known.GetProperty("pdf").GetString()!).Should().StartWith("%PDF"u8.ToArray());
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        malformed.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await _api.Parcels.DidNotReceive().SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Health_200() =>
        (await Client.GetAsync(new Uri("/health", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

    public void Dispose() => _api.Dispose();
}
