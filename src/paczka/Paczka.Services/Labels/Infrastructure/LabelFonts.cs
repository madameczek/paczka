using PdfSharp.Fonts;

namespace Paczka.Services.Labels.Infrastructure;

/// <summary>
/// The label font: Lato (SIL Open Font License, Fonts/OFL.txt) embedded in the assembly – it has the Polish letters
/// and the label looks the same on every machine (containers have no system fonts).
/// </summary>
internal sealed class LabelFonts : IFontResolver
{
    public const string Family = "Lato";
    private const string Regular = "Lato-Regular";
    private const string Bold = "Lato-Bold";

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(isBold ? Bold : Regular);

    public byte[] GetFont(string faceName)
    {
        using var stream = typeof(LabelFonts).Assembly.GetManifestResourceStream($"Paczka.Services.Fonts.{faceName}.ttf")
            ?? throw new InvalidOperationException($"Embedded font {faceName} is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
