using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Paczka.Services.Labels.Core;
using Paczka.Services.Labels.Domain;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Paczka.Services.Labels.Infrastructure;

/// <summary>
/// The label as an A6 PDF: MigraDoc lays out the texts, PDFsharp draws the Code 128 bars (as vectors) on top.
/// Everything comes from the parcel's row, the document dates too – the same parcel always looks the same.
/// </summary>
internal sealed class PdfLabelRenderer : ILabelPdfRenderer
{
    private const double PageWidthMm = 105;
    private const double PageHeightMm = 148;
    private const double MarginMm = 7;
    private const double ContentMm = PageWidthMm - 2 * MarginMm;
    private const double BarcodeTopMm = 16;
    private const double BarcodeHeightMm = 20;
    private const double TextTopMm = BarcodeTopMm + BarcodeHeightMm + 2;
    private const double ModuleMm = 0.5; // width of the narrowest bar

    /// <summary>A longer word gets soft hyphens – MigraDoc breaks lines only at spaces and hyphens.</summary>
    private const int LongWord = 24;

    private static readonly double[] TextScales = [1, 0.9, 0.8, 0.7, 0.6, 0.5];

    private static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");
    private static readonly TimeZoneInfo PolishTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    /// <summary>PDFsharp keeps static font caches; a label takes milliseconds, so one at a time is enough.</summary>
    private static readonly Lock RenderLock = new();

    static PdfLabelRenderer() => GlobalFontSettings.FontResolver = new LabelFonts();

    public byte[] Render(StoredParcel parcel)
    {
        ArgumentNullException.ThrowIfNull(parcel);
        lock (RenderLock)
        {
            var layout = FitOnePage(parcel);
            using var pdf = new PdfDocument();
            var created = DateTime.SpecifyKind(parcel.CreatedAt, DateTimeKind.Utc);
            pdf.Info.Title = $"Etykieta {parcel.ParcelNumber}";
            pdf.Info.CreationDate = created;
            pdf.Info.ModificationDate = created;

            var page = pdf.AddPage();
            page.Width = XUnit.FromMillimeter(PageWidthMm);
            page.Height = XUnit.FromMillimeter(PageHeightMm);
            using (var graphics = XGraphics.FromPdfPage(page))
            {
                layout.RenderPage(graphics, 1);
                DrawBarcode(graphics, parcel.ParcelNumber);
            }

            using var stream = new MemoryStream();
            pdf.Save(stream, closeStream: false);
            return stream.ToArray();
        }
    }

    /// <summary>Normal text size, or the largest smaller one that keeps very long texts on the page.</summary>
    private static DocumentRenderer FitOnePage(StoredParcel parcel)
    {
        foreach (var scale in TextScales)
        {
            var layout = new DocumentRenderer(Layout(parcel, scale));
            layout.PrepareDocument();
            if (layout.FormattedDocument?.PageCount == 1)
            {
                return layout;
            }
        }
        throw new InvalidOperationException($"Label {parcel.ParcelNumber} does not fit on one page.");
    }

    private static void DrawBarcode(XGraphics graphics, string number)
    {
        var modules = Code128.Encode(number);
        var x = (PageWidthMm - modules.Length * ModuleMm) / 2;
        for (var i = 0; i < modules.Length;)
        {
            // neighbouring black modules = one bar (no hairline gaps)
            var end = i;
            while (end < modules.Length && modules[end] == modules[i])
            {
                end++;
            }
            if (modules[i])
            {
                graphics.DrawRectangle(XBrushes.Black,
                    XUnit.FromMillimeter(x + i * ModuleMm).Point, XUnit.FromMillimeter(BarcodeTopMm).Point,
                    XUnit.FromMillimeter((end - i) * ModuleMm).Point, XUnit.FromMillimeter(BarcodeHeightMm).Point);
            }
            i = end;
        }
    }

    private static Document Layout(StoredParcel p, double scale)
    {
        var document = new Document();
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = LabelFonts.Family;
        normal.Font.Size = 8 * scale;

        var section = document.AddSection();
        var setup = section.PageSetup;
        setup.PageWidth = Unit.FromMillimeter(PageWidthMm);
        setup.PageHeight = Unit.FromMillimeter(PageHeightMm);
        setup.LeftMargin = Unit.FromMillimeter(MarginMm);
        setup.RightMargin = Unit.FromMillimeter(MarginMm);
        setup.TopMargin = Unit.FromMillimeter(TextTopMm);
        setup.BottomMargin = Unit.FromMillimeter(10);
        setup.HeaderDistance = Unit.FromMillimeter(6);
        setup.FooterDistance = Unit.FromMillimeter(5);

        var header = section.Headers.Primary.AddParagraph();
        header.Format.TabStops.AddTabStop(Unit.FromMillimeter(ContentMm), TabAlignment.Right);
        Bold(header, "PACZKA", 16);
        header.AddTab();
        Bold(header, $"Gabaryt {p.BoxSize}", 16);

        var footer = section.Footers.Primary.AddParagraph("Środowisko testowe – to nie jest prawdziwa przesyłka.");
        footer.Format.Font.Size = 6.5;
        footer.Format.Alignment = ParagraphAlignment.Center;

        var number = section.AddParagraph();
        number.Format.Alignment = ParagraphAlignment.Center;
        number.Format.SpaceAfter = Unit.FromMillimeter(1.5);
        Bold(number, p.ParcelNumber, 11);

        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.TopPadding = Unit.FromMillimeter(0.8);
        table.BottomPadding = Unit.FromMillimeter(0.8);
        table.Rows.LeftIndent = Unit.Zero; // default: the cell padding left of the margin
        table.AddColumn(Unit.FromMillimeter(ContentMm));

        var point = Box(table, "PUNKT ODBIORU");
        Bold(point.AddParagraph(), p.PointCode, 16 * scale);
        Line(point, $"{p.PointStreet} {p.PointBuilding}");
        Line(point, $"{p.PointZipCode} {p.PointCity}");

        var recipient = Box(table, "ODBIORCA");
        Party(recipient, 9.5 * scale, p.RecipientFirstName, p.RecipientLastName, p.RecipientCompanyName, p.RecipientStreet,
            p.RecipientBuilding, p.RecipientFlat, p.RecipientPostCode, p.RecipientCity, p.RecipientPhone);

        var sender = Box(table, "NADAWCA");
        Party(sender, 8 * scale, p.SenderFirstName, p.SenderLastName, p.SenderCompanyName, p.SenderStreet,
            p.SenderBuilding, p.SenderFlat, p.SenderPostCode, p.SenderCity, p.SenderPhone);

        var card = SizeCards.For(Enum.Parse<Contracts.BoxSize>(p.BoxSize));
        var details = Box(table, "PRZESYŁKA");
        Line(details, $"{card.HeightCm} × {card.WidthCm} × {card.LengthCm} cm, do {card.MaxWeightKg} kg");
        Line(details, $"Wartość: {p.PackValuePln.ToString(Polish)} zł, ubezpieczenie: {(p.Insurance ? "tak" : "nie")}");
        if (p.CodAmountGrosze is { } cod)
        {
            Bold(details.AddParagraph(), $"Pobranie: {Money(cod)} zł", 10 * scale);
        }
        if (!string.IsNullOrWhiteSpace(p.SenderOrders))
        {
            Line(details, $"Numer zamówienia: {p.SenderOrders}");
        }
        Line(details, $"Nadano: {CreatedDate(p.CreatedAt)}");
        return document;
    }

    private static Cell Box(Table table, string title)
    {
        var cell = table.AddRow().Cells[0];
        var heading = cell.AddParagraph(title);
        heading.Format.Font.Size = 6;
        return cell;
    }

    private static void Party(Cell cell, double size, string? firstName, string? lastName, string? company, string? street,
        string? building, string? flat, string? postCode, string? city, string phone)
    {
        foreach (var line in new[] { company, $"{firstName} {lastName}".Trim() })
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                Bold(cell.AddParagraph(), line, size);
            }
        }
        var address = $"{street} {building}".Trim();
        Line(cell, string.IsNullOrWhiteSpace(flat) ? address : $"{address} m. {flat}");
        Line(cell, $"{postCode} {city}");
        Line(cell, $"tel. {phone}");
    }

    private static void Line(Cell cell, string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            cell.AddParagraph(Breakable(text.Trim()));
        }
    }

    private static void Bold(Paragraph paragraph, string text, double size) =>
        paragraph.AddFormattedText(Breakable(text), TextFormat.Bold).Size = size;

    private static string Breakable(string text) => string.Join(' ', text.Split(' ').Select(word =>
        word.Length <= LongWord ? word : string.Join('­', word.Chunk(LongWord).Select(c => new string(c)))));

    private static string Money(int grosze) => (grosze / 100m).ToString("0.00", Polish);

    private static string CreatedDate(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), PolishTime).ToString("dd.MM.yyyy", Polish);
}
