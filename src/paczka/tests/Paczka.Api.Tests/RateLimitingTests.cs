using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Paczka.Api.RateLimiting;

namespace Paczka.Api.Tests;

/// <summary>Every POST counts, so an empty body (400) is enough here.</summary>
public sealed class RateLimitingTests : IDisposable
{
    private const string Header = "X-Client-Ip";

    private readonly ApiFactory _api = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client(int limit, string header = "") => _api.WithWebHostBuilder(b =>
    {
        b.UseSetting("RateLimiting:PermitLimit", limit.ToString(CultureInfo.InvariantCulture));
        b.UseSetting("RateLimiting:ClientIpHeader", header);
    }).CreateClient();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? ip = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/v1/labels", UriKind.Relative));
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        if (ip is not null)
        {
            request.Headers.Add(Header, ip);
        }
        return await client.SendAsync(request, Ct);
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string? ip = null)
    {
        using var response = await PostAsync(client, ip);
        return response.StatusCode;
    }

    [Fact]
    public async Task CreateLabel_OverTheLimit_429WithCodeAndRetryAfter()
    {
        var client = Client(2);
        (await StatusAsync(client)).Should().Be(HttpStatusCode.BadRequest);
        (await StatusAsync(client)).Should().Be(HttpStatusCode.BadRequest);

        using var response = await PostAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        response.Headers.RetryAfter!.Delta!.Value.TotalSeconds.Should().BeInRange(1, 60);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("code").GetString().Should().Be("RATE_LIMITED");
    }

    [Fact]
    public async Task CreateLabel_OverTheLimit_OtherEndpointsStillAnswer()
    {
        var client = Client(1);
        await StatusAsync(client);
        (await StatusAsync(client)).Should().Be(HttpStatusCode.TooManyRequests);

        foreach (var path in new[] { "/api/v1/labels/PA00000010016", "/api/v1/points/search?q=krakow", "/health" })
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
            response.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests, path);
        }
    }

    [Fact]
    public async Task CreateLabel_ClientIpHeaderConfigured_LimitPerAddress()
    {
        var client = Client(1, Header);

        (await StatusAsync(client, "203.0.113.1")).Should().Be(HttpStatusCode.BadRequest);
        (await StatusAsync(client, "203.0.113.2")).Should().Be(HttpStatusCode.BadRequest);
        (await StatusAsync(client, "203.0.113.1")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("a", "b")]
    [InlineData("203.0.113.1, 203.0.113.9", null)]
    public async Task CreateLabel_HeaderIsNotOneAddress_LimitByConnection(string first, string? second)
    {
        var client = Client(1, Header);

        (await StatusAsync(client, first)).Should().Be(HttpStatusCode.BadRequest);
        (await StatusAsync(client, second)).Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task CreateLabel_ClientIpHeaderNotConfigured_HeaderIgnored()
    {
        var client = Client(1);

        (await StatusAsync(client, "203.0.113.1")).Should().Be(HttpStatusCode.BadRequest);
        (await StatusAsync(client, "203.0.113.2")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("PermitLimit", "0")]
    [InlineData("WindowSeconds", "0")]
    public void ValueOutOfRange_StartupCheckFails(string key, string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>($"RateLimiting:{key}", value)]).Build();
        using var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration).AddLabelRateLimiting().BuildServiceProvider();

        // the check the host runs before it starts (ValidateOnStart)
        services.GetRequiredService<IStartupValidator>().Invoking(v => v.Validate())
            .Should().Throw<OptionsValidationException>().Which.Message.Should().Contain(key);
    }

    public void Dispose() => _api.Dispose();
}
