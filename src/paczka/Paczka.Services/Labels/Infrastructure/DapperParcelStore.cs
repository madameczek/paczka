using System.Data;
using Dapper;
using Paczka.Services.Labels.Core;
using Paczka.Services.Shared.Infrastructure;

namespace Paczka.Services.Labels.Infrastructure;

/// <summary><c>sp_SaveParcel</c> with Dapper; return value 1 = unknown point.</summary>
internal sealed class DapperParcelStore(SqlConnectionFactory connections) : IParcelStore
{
    private const int PointNotFound = 1;

    public async Task<SavedParcel?> SaveAsync(ParcelToSave parcel, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        var r = parcel.Request;
        var p = new DynamicParameters();
        p.Add("PointCode", r.PointCode);
        p.Add("BoxSize", r.BoxSize.ToString());
        p.Add("PackValuePln", parcel.PackValuePln);
        p.Add("CodAmountGrosze", parcel.CodAmountGrosze);
        p.Add("TransferDescription", r.TransferDescription);
        p.Add("Insurance", r.Insurance);
        p.Add("PackPaid", parcel.PackPaid);
        p.Add("PackPriceGrosze", parcel.PackPriceGrosze);
        p.Add("RecipientFirstName", r.Recipient.FirstName);
        p.Add("RecipientLastName", r.Recipient.LastName);
        p.Add("RecipientCompanyName", r.Recipient.CompanyName);
        p.Add("RecipientEmail", r.Recipient.Email);
        p.Add("RecipientPhone", r.Recipient.PhoneNumber);
        p.Add("RecipientStreet", r.Recipient.StreetName);
        p.Add("RecipientBuilding", r.Recipient.BuildingNumber);
        p.Add("RecipientFlat", r.Recipient.FlatNumber);
        p.Add("RecipientCity", r.Recipient.City);
        p.Add("RecipientPostCode", r.Recipient.PostCode);
        p.Add("SenderFirstName", r.Sender.FirstName);
        p.Add("SenderLastName", r.Sender.LastName);
        p.Add("SenderCompanyName", r.Sender.CompanyName);
        p.Add("SenderEmail", r.Sender.Email);
        p.Add("SenderPhone", r.Sender.PhoneNumber);
        p.Add("SenderStreet", r.Sender.StreetName);
        p.Add("SenderBuilding", r.Sender.BuildingNumber);
        p.Add("SenderFlat", r.Sender.FlatNumber);
        p.Add("SenderCity", r.Sender.City);
        p.Add("SenderPostCode", r.Sender.PostCode);
        p.Add("SenderOrders", r.OrderReference);
        p.Add("ParcelNumber", dbType: DbType.AnsiStringFixedLength, size: 13, direction: ParameterDirection.Output);
        p.Add("PointId", dbType: DbType.Int32, direction: ParameterDirection.Output);
        p.Add("ResolvedPointCode", dbType: DbType.AnsiString, size: 15, direction: ParameterDirection.Output);
        p.Add("ReturnValue", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);

        await using var connection = await connections.OpenAsync(ct).ConfigureAwait(false);
        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.sp_SaveParcel", p, commandType: CommandType.StoredProcedure, cancellationToken: ct)).ConfigureAwait(false);

        if (p.Get<int>("ReturnValue") == PointNotFound)
        {
            return null;
        }
        return new SavedParcel(p.Get<string>("ParcelNumber"), p.Get<int>("PointId"), p.Get<string>("ResolvedPointCode"));
    }

    public async Task<StoredParcel?> GetAsync(string parcelNumber, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct).ConfigureAwait(false);
        return await connection.QuerySingleOrDefaultAsync<StoredParcel>(new CommandDefinition(
            "dbo.sp_GetParcel", new { ParcelNumber = parcelNumber }, commandType: CommandType.StoredProcedure, cancellationToken: ct)).ConfigureAwait(false);
    }
}

/// <summary>Baseline PDF (D10): the sample label (embedded resource).</summary>
internal sealed class StaticLabelPdfRenderer : ILabelPdfRenderer
{
    private static readonly Lazy<byte[]> Pdf = new(() =>
    {
        using var stream = typeof(StaticLabelPdfRenderer).Assembly.GetManifestResourceStream("Paczka.Services.label.pdf")
            ?? throw new InvalidOperationException("Embedded label.pdf is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    });

    public Task<byte[]> RenderAsync(SavedParcel parcel, CancellationToken ct) => Task.FromResult(Pdf.Value);
}
