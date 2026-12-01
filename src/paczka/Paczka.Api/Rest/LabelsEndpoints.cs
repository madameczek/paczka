using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Paczka.Api.RateLimiting;
using Paczka.Contracts;
using Paczka.Services.Labels.Core;

namespace Paczka.Api.Rest;

/// <summary>A created label. <c>pdf</c> is base64 in JSON.</summary>
/// <param name="ParcelNumber">Parcel number: PA + 10 digits + check digit, e.g. PA00000010016.</param>
/// <param name="Token">Secret that opens the label again (header <c>Label-Token</c> of GET).</param>
/// <param name="Price">Price in PLN.</param>
/// <param name="Pdf">The label PDF.</param>
/// <param name="PointCode">Code of the pickup point.</param>
/// <param name="PointId">Number of the pickup point.</param>
public sealed record LabelResponse(string ParcelNumber, string Token, decimal Price, byte[] Pdf, string PointCode, int PointId);

/// <summary>
/// <c>POST /api/v1/labels</c> → <c>CreateLabelCommand</c>: 201 Created + Location of the
/// new label. 400 = our stricter field rules, all at once (DataAnnotations, before the endpoint runs);
/// 422 = a business code from the command (e.g. POINT_NOT_FOUND), as <c>ProblemDetails</c> with <c>code</c>.
/// <c>GET /api/v1/labels/{parcelNumber}</c> = the same label again; needs the label's token.
/// Tokens and keys travel in headers, never in the URL: URLs end up in logs.
/// </summary>
internal sealed class LabelsEndpoints : IApiEndpoint
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string LabelTokenHeader = "Label-Token";

    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost(RouteConsts.Labels, async Task<Results<Created<LabelResponse>, ValidationProblem, ProblemHttpResult>> (
                LabelRequest request, [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
                CreateLabelHandler handler, HttpResponse response, CancellationToken ct) =>
            {
                if (!Guid.TryParseExact(idempotencyKey, "D", out var key) || key == Guid.Empty)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [IdempotencyKeyHeader] = ["The header must be a UUID."],
                    });
                }
                var result = await handler.HandleAsync(new CreateLabelCommand(request, key), ct);
                if (!result.IsSuccess)
                {
                    return TypedResults.Problem(
                        statusCode: StatusCodes.Status422UnprocessableEntity,
                        title: "The label could not be created.",
                        detail: result.Error!.Message,
                        extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
                }
                var label = ToResponse(result.Value);
                response.Headers.CacheControl = "no-store";
                return TypedResults.Created($"{RouteConsts.Base}/{RouteConsts.Labels}/{label.ParcelNumber}", label);
            })
            .RequireRateLimiting(RateLimitingSetup.CreateLabelPolicy)
            .WithName("CreateLabel")
            .WithTags("Labels")
            .WithSummary("Create a parcel and its label")
            .WithDescription("The Idempotency-Key header (a UUID made by the client) is required: the same key with the same data returns the first parcel, with other data 422 IDEMPOTENCY_KEY_REUSED. Fetch the label again with GET /labels/{parcelNumber} and the token of this answer. Price: S 11.90, M 13.90, L 16.90 PLN. Amounts in PLN; COD (cashOnDeliveryAmount) needs a transferDescription and a point that offers it (422 COD_NOT_AVAILABLE otherwise).")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        api.MapGet(RouteConsts.LabelByNumber, async Task<Results<Ok<LabelResponse>, NotFound>> (
                string parcelNumber, [FromHeader(Name = LabelTokenHeader)] string? labelToken,
                GetLabelQuery query, HttpResponse response, CancellationToken ct) =>
            {
                response.Headers.CacheControl = "no-store";
                return await query.HandleAsync(parcelNumber, labelToken, ct) is { } label ? TypedResults.Ok(ToResponse(label)) : TypedResults.NotFound();
            })
            .WithName("GetLabel")
            .WithTags("Labels")
            .WithSummary("A created label again, by parcel number")
            .WithDescription("Returns the label of an existing parcel without creating a new one. Needs the label's token in the Label-Token header. Unknown number, missing or wrong token → 404.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static LabelResponse ToResponse(CreatedLabel label) =>
        new(label.ParcelNumber, label.Token, label.PricePln, label.Pdf, label.PointCode, label.PointId);
}
