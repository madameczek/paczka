using Microsoft.AspNetCore.Http.HttpResults;
using Paczka.Contracts;
using Paczka.Services.Labels.Core;

namespace Paczka.Api.Rest;

/// <summary>A created label (D26). <c>pdf</c> is base64 in JSON.</summary>
/// <param name="ParcelNumber">Parcel number: PA + 10 digits + check digit, e.g. PA00000010016.</param>
/// <param name="Price">Price in PLN.</param>
/// <param name="Pdf">The label PDF.</param>
/// <param name="PointCode">Code of the pickup point.</param>
/// <param name="PointId">Number of the pickup point.</param>
public sealed record LabelResponse(string ParcelNumber, decimal Price, byte[] Pdf, string PointCode, int PointId);

/// <summary>
/// <c>POST /api/v1/labels</c> → <c>CreateLabelCommand</c> (D22): 201 Created + Location of the
/// new label. 400 = our stricter field rules, all at once (DataAnnotations, before the endpoint runs);
/// 422 = a business code from the command (e.g. POINT_NOT_FOUND), as <c>ProblemDetails</c> with <c>code</c>.
/// <c>GET /api/v1/labels/{parcelNumber}</c> = the same label again, no new parcel (a POST always creates one).
/// </summary>
internal sealed class LabelsEndpoints : IApiEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapPost(RouteConsts.Labels, async Task<Results<Created<LabelResponse>, ProblemHttpResult>> (
                LabelRequest request, CreateLabelHandler handler, CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new CreateLabelCommand(request), ct);
                if (!result.IsSuccess)
                {
                    return TypedResults.Problem(
                        statusCode: StatusCodes.Status422UnprocessableEntity,
                        title: "The label could not be created.",
                        detail: result.Error!.Message,
                        extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
                }
                var label = ToResponse(result.Value);
                return TypedResults.Created($"{RouteConsts.Base}/{RouteConsts.Labels}/{label.ParcelNumber}", label);
            })
            .WithName("CreateLabel")
            .WithTags("Labels")
            .WithSummary("Create a parcel and its label")
            .WithDescription("Every call creates a new parcel (no duplicate protection); fetch the label again with GET /labels/{parcelNumber}. Price: S 11.90, M 13.90, L 16.90 PLN. Amounts in PLN; COD (cashOnDeliveryAmount) needs a transferDescription.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        api.MapGet(RouteConsts.LabelByNumber, async Task<Results<Ok<LabelResponse>, NotFound>> (
                string parcelNumber, GetLabelQuery query, CancellationToken ct) =>
                await query.HandleAsync(parcelNumber, ct) is { } label ? TypedResults.Ok(ToResponse(label)) : TypedResults.NotFound())
            .WithName("GetLabel")
            .WithTags("Labels")
            .WithSummary("A created label again, by parcel number")
            .WithDescription("Returns the label of an existing parcel without creating a new one. Unknown number → 404.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static LabelResponse ToResponse(CreatedLabel label) =>
        new(label.ParcelNumber, label.PricePln, label.Pdf, label.PointCode, label.PointId);
}
