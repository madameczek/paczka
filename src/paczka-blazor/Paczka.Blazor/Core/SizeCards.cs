using Paczka.Contracts;

namespace Paczka.Blazor.Core;

/// <param name="MaxWeight">kg</param>
/// <param name="Price">PLN</param>
public sealed record SizeCard(BoxSize Size, string Dimensions, int MaxWeight, decimal Price);

/// <summary>The same values as SizeCards.cs in the API.</summary>
public static class SizeCards
{
    public static IReadOnlyList<SizeCard> All { get; } =
    [
        new(BoxSize.S, "8 × 38 × 60 cm", 5, 11.90m),
        new(BoxSize.M, "19 × 38 × 60 cm", 15, 13.90m),
        new(BoxSize.L, "38 × 38 × 60 cm", 25, 16.90m),
    ];

    public static SizeCard For(BoxSize size) => All.First(c => c.Size == size);
}
