using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using Paczka.Contracts;
using Paczka.Services.Labels.Domain;
using Paczka.Services.Shared.Core;

namespace Paczka.Services.Labels.Core;

/// <summary>
/// Create a label (D22): REST <c>POST /api/v1/labels</c>, which sends <see cref="PackPaid"/> = <c>false</c>.
/// </summary>
/// <param name="IdempotencyKey">The caller's key: a retry with the same key and data gets the first parcel, not a new one.</param>
public sealed record CreateLabelCommand(LabelRequest Request, Guid IdempotencyKey, bool PackPaid = false);

/// <summary>A created parcel: what REST returns as JSON.</summary>
public sealed record CreatedLabel(
    string ParcelNumber, string Token, int PriceGrosze, byte[] Pdf, string PointCode, int PointId)
{
    public decimal PricePln => PriceGrosze / 100m;
}

/// <summary>What <c>sp_SaveParcel</c> needs – flat, in the DB's units (PLN whole, grosze).</summary>
public sealed record ParcelToSave(
    LabelRequest Request, int PackValuePln, int? CodAmountGrosze, int PackPriceGrosze, bool PackPaid,
    Guid IdempotencyKey, byte[] RequestHash, string NewLabelToken);

/// <summary>Result of <c>sp_SaveParcel</c>: the new parcel, or the first one of a repeated idempotency key.</summary>
public sealed record SavedParcel(string ParcelNumber, string LabelToken);

/// <summary>
/// A saved parcel with its point's address, as <c>sp_GetParcel</c> returns it – all the label needs.
/// Dapper fills the properties by column name: keep them in step with the procedure's SELECT.
/// </summary>
public sealed record StoredParcel
{
    public required string ParcelNumber { get; init; }
    public required int PointId { get; init; }
    public required string PointCode { get; init; }
    public required string PointCity { get; init; }
    public string? PointZipCode { get; init; }
    public string? PointStreet { get; init; }
    public string? PointBuilding { get; init; }
    public required string BoxSize { get; init; }
    public required int PackValuePln { get; init; }
    public int? CodAmountGrosze { get; init; }
    public bool Insurance { get; init; }
    public required int PackPriceGrosze { get; init; }
    public string? RecipientFirstName { get; init; }
    public string? RecipientLastName { get; init; }
    public string? RecipientCompanyName { get; init; }
    public required string RecipientPhone { get; init; }
    public string? RecipientStreet { get; init; }
    public string? RecipientBuilding { get; init; }
    public string? RecipientFlat { get; init; }
    public string? RecipientCity { get; init; }
    public string? RecipientPostCode { get; init; }
    public string? SenderFirstName { get; init; }
    public string? SenderLastName { get; init; }
    public string? SenderCompanyName { get; init; }
    public required string SenderPhone { get; init; }
    public required string SenderStreet { get; init; }
    public required string SenderBuilding { get; init; }
    public string? SenderFlat { get; init; }
    public required string SenderCity { get; init; }
    public required string SenderPostCode { get; init; }
    public string? SenderOrders { get; init; }

    /// <summary>UTC.</summary>
    public required DateTime CreatedAt { get; init; }

    /// <summary>Personal data stays out of logs.</summary>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("ParcelNumber = ").Append(ParcelNumber).Append(", personal data hidden");
        return true;
    }
}

/// <summary>Parcels – one method per stored procedure (D22): <c>sp_SaveParcel</c>, <c>sp_GetParcel</c>.</summary>
public interface IParcelStore
{
    /// <returns>A business error when the point is unknown or the idempotency key belongs to other data.</returns>
    Task<Result<SavedParcel>> SaveAsync(ParcelToSave parcel, CancellationToken ct);

    /// <returns><c>null</c> when there is no parcel with this number and token.</returns>
    Task<StoredParcel?> GetAsync(string parcelNumber, string labelToken, CancellationToken ct);
}

/// <summary>Label PDF, made from the parcel's row only: POST and GET /labels/{number} give the same label.</summary>
public interface ILabelPdfRenderer
{
    byte[] Render(StoredParcel parcel);
}

/// <summary>Validate (first error) → price → save → read back → PDF (arch §3.3).</summary>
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
            command.PackPaid,
            command.IdempotencyKey,
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)),
            LabelToken.New());

        var saved = await store.SaveAsync(parcel, ct).ConfigureAwait(false);
        if (!saved.IsSuccess)
        {
            return Result<CreatedLabel>.Failure(saved.Error!);
        }

        // read back, so the label is made from the same row as a later GET (and as the first answer of a repeated key)
        var (number, token) = saved.Value;
        var stored = await store.GetAsync(number, token, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Parcel {number} was saved but cannot be read.");
        return Result<CreatedLabel>.Success(new CreatedLabel(
            number, token, stored.PackPriceGrosze, renderer.Render(stored), stored.PointCode, stored.PointId));
    }
}
