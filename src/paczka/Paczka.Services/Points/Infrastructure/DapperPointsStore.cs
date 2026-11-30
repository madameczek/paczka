using System.Data;
using Dapper;
using Paczka.Contracts;
using Paczka.Services.Points.Core;
using Paczka.Services.Shared.Infrastructure;

namespace Paczka.Services.Points.Infrastructure;

/// <summary><c>sp_GetPoints</c> (all points) with Dapper (D13a).</summary>
internal sealed class DapperPointsStore(SqlConnectionFactory connections) : IPointsStore
{
    public async Task<IReadOnlyList<Point>> GetAllAsync(CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct).ConfigureAwait(false);
        var rows = await connection.QueryAsync<PointRow>(
            new CommandDefinition("dbo.sp_GetPoints", commandType: CommandType.StoredProcedure, cancellationToken: ct)).ConfigureAwait(false);
        return [.. rows.Select(r => r.ToPoint())];
    }

    /// <summary>Row shape of <c>sp_GetPoints</c> (the columns the API needs).</summary>
    private sealed class PointRow
    {
        public int PointId { get; init; }
        public string PointCode { get; init; } = "";
        public string City { get; init; } = "";
        public string? District { get; init; }
        public string? Province { get; init; }
        public string? ZipCode { get; init; }
        public string? StreetName { get; init; }
        public string? BuildingNumber { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public string? OpeningHours { get; init; }
        public string? Location { get; init; }
        public bool CashOnDelivery { get; init; }
        public bool Available { get; init; }

        public Point ToPoint() => new()
        {
            PointId = PointId,
            PointCode = PointCode,
            City = City,
            District = District,
            Province = Province,
            ZipCode = ZipCode,
            StreetName = StreetName,
            BuildingNumber = BuildingNumber,
            Latitude = (double?)Latitude,
            Longitude = (double?)Longitude,
            OpeningHours = OpeningHours,
            Location = Location,
            CashOnDelivery = CashOnDelivery,
            Available = Available,
        };
    }
}
