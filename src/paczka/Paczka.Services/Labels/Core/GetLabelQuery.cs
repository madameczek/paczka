using Paczka.Services.Labels.Domain;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Labels.Core;

/// <summary>
/// A label again, by parcel number – without creating a new parcel (REST GET /api/v1/labels/{parcelNumber}).
/// <c>null</c> = no such parcel.
/// </summary>
public sealed class GetLabelQuery(IParcelStore store, ILabelPdfRenderer renderer) : IHandler
{
    public async Task<CreatedLabel?> HandleAsync(string parcelNumber, CancellationToken ct)
    {
        // a malformed number or a wrong check digit cannot exist – no database call
        if (!ParcelNumberFormat.IsValid(parcelNumber))
        {
            return null;
        }
        var parcel = await store.GetAsync(parcelNumber, ct).ConfigureAwait(false);
        if (parcel is null)
        {
            return null;
        }
        var pdf = await renderer.RenderAsync(new SavedParcel(parcel.ParcelNumber, parcel.PointId, parcel.PointCode), ct).ConfigureAwait(false);
        return new CreatedLabel(parcelNumber, parcel.PackPriceGrosze, pdf, parcel.PointCode, parcel.PointId);
    }
}
