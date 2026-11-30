namespace Paczka.Services.Labels.Domain;

/// <summary>
/// Amount conversions to the units the API and the DB use (D24). The validator keeps values inside
/// <see cref="MaxPackValuePln"/> / <see cref="MaxCodGrosze"/> before these run; outside them they throw
/// (checked), never wrap around.
/// </summary>
public static class Amounts
{
    /// <summary>Upper bound of the declared value (the DB column is INT).</summary>
    public const decimal MaxPackValuePln = 999_999m;

    /// <summary>6 digits in grosze = 9 999.99 PLN.</summary>
    public const int MaxCodGrosze = 999_999;

    /// <summary>Declared value: whole PLN, rounded up.</summary>
    public static int PackValuePln(decimal pln) => checked((int)decimal.Ceiling(pln));

    /// <summary>COD amount: integer grosze (PLN × 100).</summary>
    public static int Grosze(decimal pln) => checked((int)decimal.Round(pln * 100m, 0, MidpointRounding.AwayFromZero));

    /// <summary>True when <paramref name="pln"/> converts to 1–999 999 grosze with no rounding.</summary>
    public static bool IsValidCod(decimal pln) =>
        pln is > 0 and <= MaxCodGrosze / 100m && pln * 100 == decimal.Truncate(pln * 100);
}
