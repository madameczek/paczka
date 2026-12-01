using Paczka.Contracts;

namespace Paczka.Blazor.Points;

/// <summary>The visible map area.</summary>
public sealed record MapBounds(double South, double West, double North, double East)
{
    /// <summary>Points without coordinates are not on the map, so not inside either.</summary>
    public bool Contains(Point p) =>
        p.Latitude >= South && p.Latitude <= North && p.Longitude >= West && p.Longitude <= East;
}
