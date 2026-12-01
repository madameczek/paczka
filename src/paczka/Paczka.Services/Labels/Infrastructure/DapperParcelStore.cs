using System.Data;
using Dapper;
using Paczka.Services.Labels.Core;
using Paczka.Services.Labels.Domain;
using Paczka.Services.Shared.Core;
using Paczka.Services.Shared.Infrastructure;

namespace Paczka.Services.Labels.Infrastructure;

/// <summary>The parcel procedures with Dapper.</summary>
internal sealed class DapperParcelStore(SqlConnectionFactory connections) : IParcelStore
{
    // return values of sp_SaveParcel
    private const int PointNotFound = 1;
    private const int IdempotencyKeyReused = 2;
    private const int CodNotAvailable = 3;

    public async Task<Result<SavedParcel>> SaveAsync(ParcelToSave parcel, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        var r = parcel.Request;
        var p = new DynamicParameters();
        p.Add("IdempotencyKey", parcel.IdempotencyKey);
        p.Add("RequestHash", parcel.RequestHash, DbType.Binary, size: 32);
        p.Add("NewLabelToken", parcel.NewLabelToken, DbType.AnsiStringFixedLength, size: LabelToken.Length);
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
        p.Add("LabelToken", dbType: DbType.AnsiStringFixedLength, size: LabelToken.Length, direction: ParameterDirection.Output);
        p.Add("ReturnValue", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);

        await using var connection = await connections.OpenAsync(ct).ConfigureAwait(false);
        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.sp_SaveParcel", p, commandType: CommandType.StoredProcedure, cancellationToken: ct)).ConfigureAwait(false);

        return p.Get<int>("ReturnValue") switch
        {
            PointNotFound => Failure(ErrorCodes.PointNotFound),
            IdempotencyKeyReused => Failure(ErrorCodes.IdempotencyKeyReused),
            CodNotAvailable => Failure(ErrorCodes.CodNotAvailable),
            _ => Result<SavedParcel>.Success(new SavedParcel(p.Get<string>("ParcelNumber"), p.Get<string>("LabelToken"))),
        };

        static Result<SavedParcel> Failure(string code) => Result<SavedParcel>.Failure(code, ErrorCodes.MessageFor(code));
    }

    public async Task<StoredParcel?> GetAsync(string parcelNumber, string labelToken, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct).ConfigureAwait(false);
        return await connection.QuerySingleOrDefaultAsync<StoredParcel>(new CommandDefinition(
            "dbo.sp_GetParcel", new { ParcelNumber = parcelNumber, LabelToken = labelToken }, commandType: CommandType.StoredProcedure, cancellationToken: ct)).ConfigureAwait(false);
    }
}
