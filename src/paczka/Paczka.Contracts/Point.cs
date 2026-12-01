namespace Paczka.Contracts;

/// <summary>A pickup point.</summary>
public sealed record Point
{
    /// <summary>Point code used in the label request, e.g. <c>ZZ-900001</c> (max 15 chars).</summary>
    public required string PointCode { get; init; }

    /// <summary>Unique point number.</summary>
    public required int PointId { get; init; }

    public required string City { get; init; }
    public string? District { get; init; }
    public string? Province { get; init; }
    public string? ZipCode { get; init; }
    public string? StreetName { get; init; }
    public string? BuildingNumber { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }

    /// <summary>Free Polish text, e.g. <c>Pn-Pt:09:00-18:00, So: nieczynne</c>.</summary>
    public string? OpeningHours { get; init; }

    /// <summary>Free-text description of where the point is.</summary>
    public string? Location { get; init; }

    /// <summary>Parcels with cash on delivery can be sent to this point.</summary>
    public bool CashOnDelivery { get; init; }
    public bool Available { get; init; }
}
