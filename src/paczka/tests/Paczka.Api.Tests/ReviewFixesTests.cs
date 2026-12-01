using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Paczka.Contracts;
using Paczka.Services.Labels.Core;
using Paczka.Services.Shared.Core;
using Paczka.Tests.Common;

namespace Paczka.Api.Tests;

/// <summary>Step 4 code review: the error-case table through REST, empty strings, CORS preflight.</summary>
public sealed class ReviewFixesTests : IDisposable
{
    private readonly ApiFactory _api = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ReviewFixesTests()
    {
        _api.Points.GetAllAsync(Arg.Any<CancellationToken>()).Returns([TestData.Point("ZZ-900001", "Warszawa", 900001)]);
        _api.Parcels.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>())
            .Returns(Result<SavedParcel>.Success(new SavedParcel("PA00000010016", StoredParcels.Token)));
        _api.Parcels.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(StoredParcels.Sample());
    }

    private HttpClient Client => _api.ClientWithHeaders();

    public static TheoryData<string> AllCases => [.. ErrorCases.Ids()];

    /// <summary>
    /// D29: every error case through POST /labels. DTO rules → 400; accepted → success;
    /// a business error → 422 with its code.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllCases))]
    public async Task PostLabel_ErrorCase_RestOutcome(string id)
    {
        var errorCase = ErrorCases.Get(id);

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), errorCase.Request(), Ct);

        var expected = errorCase.StricterRestRejects ? HttpStatusCode.BadRequest
            : errorCase.Code is null ? HttpStatusCode.Created
            : HttpStatusCode.UnprocessableEntity;
        response.StatusCode.Should().Be(expected, errorCase.ToString());
        if (expected == HttpStatusCode.UnprocessableEntity)
        {
            JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("code").GetString().Should().Be(errorCase.Code);
        }
    }

    [Fact]
    public async Task PostLabel_EmptyOptionalStrings_TreatedAsMissing()
    {
        var body = JsonSerializer.Serialize(TestData.SampleLabelRequest() with
        {
            Recipient = TestData.SampleRecipient() with { Email = "   ", StreetName = "  ", PostCode = "" },
            OrderReference = "",
        }, JsonSerializerOptions.Web);

        var response = await Client.PostAsync(new Uri("/api/v1/labels", UriKind.Relative), new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        await _api.Parcels.Received(1).SaveAsync(
            Arg.Is<ParcelToSave>(p => p.Request.Recipient.Email == null && p.Request.Recipient.StreetName == null && p.Request.OrderReference == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostLabel_OptionalEmailGiven_FormatChecked()
    {
        var request = TestData.SampleLabelRequest() with { Recipient = TestData.SampleRecipient() with { Email = "not-an-address" } };

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), request, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostLabel_EmptyRequiredString_400NotSaved()
    {
        var body = JsonSerializer.Serialize(TestData.SampleLabelRequest() with { PointCode = "" }, JsonSerializerOptions.Web);

        var response = await Client.PostAsync(new Uri("/api/v1/labels", UriKind.Relative), new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostLabel_SubGroszCod_400()
    {
        var request = TestData.SampleLabelRequest() with { CashOnDeliveryAmount = 23.105m, TransferDescription = "x" };

        var response = await Client.PostAsJsonAsync(new Uri("/api/v1/labels", UriKind.Relative), request, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Cors_PreflightForJsonPost_FromTheAngularOrigin_Allowed()
    {
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/labels")
        {
            Headers =
            {
                { "Origin", "http://localhost:4200" },
                { "Access-Control-Request-Method", "POST" },
                { "Access-Control-Request-Headers", "content-type,idempotency-key,label-token" },
            },
        };

        var response = await Client.SendAsync(preflight, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("http://localhost:4200");
        response.Headers.GetValues("Access-Control-Allow-Methods").Single().Should().Contain("POST");
    }

    [Fact]
    public async Task OpenApi_LabelEndpoint_Documents422()
    {
        var json = JsonDocument.Parse(await Client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Ct)).RootElement;

        json.GetProperty("paths").GetProperty("/api/v1/labels").GetProperty("post").GetProperty("responses")
            .EnumerateObject().Select(r => r.Name).Should().Contain(["201", "400", "422", "503"]);
    }

    public void Dispose() => _api.Dispose();
}
