using Paczka.Contracts;

namespace Paczka.Services.Labels.Domain;

/// <summary>What fits into a size and what it costs. The front-end shows the same values (label-form-page.ts).</summary>
public sealed record SizeCard(BoxSize Size, int HeightCm, int WidthCm, int LengthCm, int MaxWeightKg, int PriceGrosze);

public static class SizeCards
{
    public static IReadOnlyList<SizeCard> All { get; } =
    [
        new(BoxSize.S, 8, 38, 60, 5, 1190),
        new(BoxSize.M, 19, 38, 60, 15, 1390),
        new(BoxSize.L, 38, 38, 60, 25, 1690),
    ];

    public static SizeCard For(BoxSize size) =>
        All.FirstOrDefault(c => c.Size == size) ?? throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown box size.");
}
