using Paczka.Services.Labels.Domain;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Labels.Core;

/// <summary>
/// A label again, by parcel number – without creating a new parcel (REST GET /api/v1/labels/{parcelNumber}).
/// <c>null</c> = no such parcel, or the token is not its token (the caller cannot tell which).
/// </summary>
public sealed class GetLabelQuery(IParcelStore store, ILabelPdfRenderer renderer) : IHandler
{
    public async Task<CreatedLabel?> HandleAsync(string parcelNumber, string? token, CancellationToken ct)
    {
        // a malformed number, a wrong check digit or a malformed token cannot exist – no database call
        if (!ParcelNumberFormat.IsValid(parcelNumber) || !LabelToken.IsWellFormed(token))
        {
            return null;
        }
        var parcel = await store.GetAsync(parcelNumber, token!, ct).ConfigureAwait(false);
        if (parcel is null)
        {
            return null;
        }
        var pdf = renderer.Render(parcel);
        return new CreatedLabel(parcelNumber, token!, parcel.PackPriceGrosze, pdf, parcel.PointCode, parcel.PointId);
    }
}
