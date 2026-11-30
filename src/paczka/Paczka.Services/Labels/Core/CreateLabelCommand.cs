using FluentValidation;
using Paczka.Contracts;
using Paczka.Services.Labels.Domain;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Labels.Core;

/// <summary>
/// Create a label (D22): REST <c>POST /api/v1/labels</c>, which sends <see cref="PackPaid"/> = <c>false</c>.
/// </summary>
public sealed record CreateLabelCommand(LabelRequest Request, bool PackPaid = false);

/// <summary>A created parcel: what REST returns as JSON.</summary>
public sealed record CreatedLabel(
    string ParcelNumber, int PriceGrosze, byte[] Pdf, string PointCode, int PointId)
{
    public decimal PricePln => PriceGrosze / 100m;
}

/// <summary>What <c>sp_SaveParcel</c> needs – flat, in the DB's units (PLN whole, grosze).</summary>
public sealed record ParcelToSave(
    LabelRequest Request, int PackValuePln, int? CodAmountGrosze, int PackPriceGrosze, bool PackPaid);

/// <summary>Result of <c>sp_SaveParcel</c>; <c>null</c> from the store = unknown point.</summary>
public sealed record SavedParcel(string ParcelNumber, int PointId, string PointCode);

/// <summary>
/// A saved parcel as <c>sp_GetParcel</c> returns it (no personal data). Dapper maps a positional record only when
/// every column has a matching parameter – keep it in step with the procedure's SELECT.
/// </summary>
public sealed record StoredParcel(string ParcelNumber, int PointId, string PointCode, int PackPriceGrosze, DateTime CreatedAt);

/// <summary>Parcels – one method per stored procedure (D22): <c>sp_SaveParcel</c>, <c>sp_GetParcel</c>.</summary>
public interface IParcelStore
{
    /// <returns><c>null</c> when the point is unknown (the procedure returned 1).</returns>
    Task<SavedParcel?> SaveAsync(ParcelToSave parcel, CancellationToken ct);

    /// <returns><c>null</c> when there is no parcel with this number.</returns>
    Task<StoredParcel?> GetAsync(string parcelNumber, CancellationToken ct);
}

/// <summary>
/// Label PDF; baseline = the static sample label (D10), a generator can replace it later. It gets only the
/// parcel's number and point, so the same PDF can be produced again for GET /labels/{number}; a real generator
/// would read the parcel row (sp_GetParcel returning the address columns too).
/// </summary>
public interface ILabelPdfRenderer
{
    Task<byte[]> RenderAsync(SavedParcel parcel, CancellationToken ct);
}

/// <summary>Validate (first error) → price → save → PDF (arch §3.3).</summary>
public sealed class CreateLabelHandler(
    IValidator<CreateLabelCommand> validator,
    IParcelStore store,
    ILabelPdfRenderer renderer) : IHandler
{
    public async Task<Result<CreatedLabel>> HandleAsync(CreateLabelCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var validation = await validator.ValidateAsync(command, ct).ConfigureAwait(false);
        if (!validation.IsValid)
        {
            var first = validation.Errors[0];
            return Result<CreatedLabel>.Failure(first.ErrorCode, first.ErrorMessage);
        }

        var request = command.Request;
        var price = SizeCards.For(request.BoxSize).PriceGrosze;
        var parcel = new ParcelToSave(
            request,
            Amounts.PackValuePln(request.PackValue),
            request.CashOnDeliveryAmount is { } cod ? Amounts.Grosze(cod) : null,
            price,
            command.PackPaid);

        var saved = await store.SaveAsync(parcel, ct).ConfigureAwait(false);
        if (saved is null)
        {
            return Result<CreatedLabel>.Failure(ErrorCodes.PointNotFound, ErrorCodes.MessageFor(ErrorCodes.PointNotFound));
        }

        var pdf = await renderer.RenderAsync(saved, ct).ConfigureAwait(false);
        return Result<CreatedLabel>.Success(new CreatedLabel(
            saved.ParcelNumber, price, pdf, saved.PointCode, saved.PointId));
    }
}
