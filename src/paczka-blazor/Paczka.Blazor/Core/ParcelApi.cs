using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paczka.Contracts;

namespace Paczka.Blazor.Core;

/// <summary>RFC 7807 problem details as the API sends them (400 with <c>errors</c>, 422 with <c>code</c>).</summary>
public sealed record ApiProblem(string? Code, Dictionary<string, string[]>? Errors);

/// <summary>The API refused, or did not answer (status 0).</summary>
public sealed class ApiException(int status, ApiProblem? problem = null, Exception? inner = null) : Exception($"API status {status}", inner)
{
    public int Status { get; } = status;
    public ApiProblem? Problem { get; } = problem;
}

/// <summary>JSON code made at build time: no reflection, so trimming cannot break it. Same settings as the API.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<Point>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(LabelRequest))]
[JsonSerializable(typeof(LabelResponse))]
[JsonSerializable(typeof(ApiProblem))]
internal sealed partial class ApiJson : JsonSerializerContext;

/// <summary>The one service for the REST API.</summary>
public sealed class ParcelApi(HttpClient http)
{
    /// <summary>Cities that have points, sorted in Polish order.</summary>
    public Task<List<string>> CitiesAsync(CancellationToken ct) =>
        SendAsync(new(HttpMethod.Get, "cities"), ApiJson.Default.ListString, ct);

    public Task<List<Point>> PointsAsync(string city, CancellationToken ct) =>
        SendAsync(new(HttpMethod.Get, $"points?city={Uri.EscapeDataString(city)}"), ApiJson.Default.ListPoint, ct);

    /// <summary>At least 3 characters, at most 20 answers.</summary>
    public Task<List<Point>> SearchPointsAsync(string text, CancellationToken ct) =>
        SendAsync(new(HttpMethod.Get, $"points/search?q={Uri.EscapeDataString(text)}"), ApiJson.Default.ListPoint, ct);

    public Task<Point> PointAsync(string code, CancellationToken ct) =>
        SendAsync(new(HttpMethod.Get, $"points/{Uri.EscapeDataString(code)}"), ApiJson.Default.Point, ct);

    /// <summary>Creates a parcel. The same key with the same request (a retry) returns the first parcel.</summary>
    public Task<LabelResponse> CreateLabelAsync(LabelRequest request, Guid idempotencyKey, CancellationToken ct) =>
        SendAsync(new(HttpMethod.Post, "labels")
        {
            Content = JsonContent.Create(request, ApiJson.Default.LabelRequest),
            Headers = { { "Idempotency-Key", idempotencyKey.ToString("D") } },
        }, ApiJson.Default.LabelResponse, ct);

    /// <summary>The same label again; only with its token (in a header: URLs end up in logs).</summary>
    public Task<LabelResponse> LabelAsync(string parcelNumber, string token, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"labels/{Uri.EscapeDataString(parcelNumber)}");
        request.Headers.TryAddWithoutValidation("Label-Token", token);   // a typed-in token may be anything: the API answers 404
        return SendAsync(request, ApiJson.Default.LabelResponse, ct);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type, CancellationToken ct)
    {
        try
        {
            using (request)
            using (var response = await http.SendAsync(request, ct))
            {
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync(type, ct) ?? throw new JsonException("Empty answer.");
                }
                ApiProblem? problem = null;
                try { problem = await response.Content.ReadFromJsonAsync(ApiJson.Default.ApiProblem, ct); }
                catch (JsonException) { }   // not from the API (gateway page): the status says enough
                throw new ApiException((int)response.StatusCode, problem);
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new ApiException(0, inner: e);   // no connection, timeout, or a sign-in page instead of JSON
        }
    }
}
