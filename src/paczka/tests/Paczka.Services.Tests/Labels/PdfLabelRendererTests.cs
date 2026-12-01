using Paczka.Services.Labels.Core;
using Paczka.Services.Labels.Infrastructure;
using Paczka.Tests.Common;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using ZXing.Common;
using ZXing.OneD;

namespace Paczka.Services.Tests.Labels;

/// <summary>The label PDF, read back with another library (PdfPig) and the bars with a barcode reader.</summary>
public sealed class PdfLabelRendererTests
{
    private static readonly PdfLabelRenderer Renderer = new();

    private static string Text(StoredParcel parcel)
    {
        using var pdf = PdfDocument.Open(Renderer.Render(parcel));
        return string.Join(' ', pdf.GetPage(1).GetWords().Select(w => w.Text));
    }

    [Fact]
    public void Render_Sample_OneA6PageWithEmbeddedFontsOnly()
    {
        using var pdf = PdfDocument.Open(Renderer.Render(StoredParcels.Sample()));

        pdf.NumberOfPages.Should().Be(1);
        pdf.GetPage(1).Width.Should().BeApproximately(297.6, 0.5);  // 105 mm
        pdf.GetPage(1).Height.Should().BeApproximately(419.5, 0.5); // 148 mm
        pdf.GetPage(1).Letters.Select(l => l.FontName).Distinct().Should().AllSatisfy(f => f.Should().Contain("Lato"));
    }

    [Theory]
    [InlineData("PA00000010016")]
    [InlineData("ZZ-900001")]
    [InlineData("Żółta 7A")]
    [InlineData("90-001 Łódź")]
    [InlineData("Świętosława Gżegżółka")]
    [InlineData("Międzyborska 48 m. 3")]
    [InlineData("tel. 500600700")]
    [InlineData("Test Sp. z o.o.")]
    [InlineData("30-001 Kraków")]
    [InlineData("Gabaryt M")]
    [InlineData("19 × 38 × 60 cm, do 15 kg")]
    [InlineData("Wartość: 100 zł, ubezpieczenie: tak")]
    [InlineData("Pobranie: 45,50 zł")]
    [InlineData("TEST-ORDER-1")]
    [InlineData("Nadano: 01.12.2026")] // Polish time, not UTC
    public void Render_Sample_TextIsOnTheLabel(string expected) =>
        Text(StoredParcels.Sample()).Should().Contain(expected);

    [Fact]
    public void Render_NoOptionalValues_NoEmptyCaptions()
    {
        var text = Text(StoredParcels.Sample() with
        {
            CodAmountGrosze = null, SenderOrders = null, Insurance = false, RecipientStreet = null, RecipientBuilding = null,
            RecipientFlat = null, RecipientCity = null, RecipientPostCode = null,
        });

        text.Should().NotContain("Pobranie").And.NotContain("Numer zamówienia").And.NotContain(" m. ").And.Contain("ubezpieczenie: nie");
    }

    [Fact]
    public void Render_LongestValues_StillOnePageInsideTheMargins()
    {
        using var pdf = PdfDocument.Open(Renderer.Render(StoredParcels.Longest()));

        pdf.NumberOfPages.Should().Be(1);
        var letters = pdf.GetPage(1).Letters;
        letters.Max(l => l.BoundingBox.Right).Should().BeLessThan(297.6 - 14);
        letters.Min(l => l.BoundingBox.Bottom).Should().BeGreaterThan(10);
    }

    [Theory]
    [InlineData("PA00000010016")]
    [InlineData("PA21470000000")]
    public void Render_Barcode_ReadsAsTheParcelNumber(string number)
    {
        using var pdf = PdfDocument.Open(Renderer.Render(StoredParcels.Sample() with { ParcelNumber = number }));

        ReadBars(pdf.GetPage(1).Paths).Should().Be(number);
    }

    [Fact]
    public void Render_SameParcel_SameContentAndTheParcelsDate()
    {
        // not the bytes: PDFsharp puts random ids and font tags into every file
        using var first = PdfDocument.Open(Renderer.Render(StoredParcels.Sample()));
        using var second = PdfDocument.Open(Renderer.Render(StoredParcels.Sample()));

        second.GetPage(1).Letters.Select(l => (l.Value, l.BoundingBox.Left, l.BoundingBox.Bottom))
            .Should().Equal(first.GetPage(1).Letters.Select(l => (l.Value, l.BoundingBox.Left, l.BoundingBox.Bottom)));
        first.Information.CreationDate.Should().StartWith("D:20261130233000");
        first.Information.Title.Should().Be("Etykieta PA00000010016");
    }

    [Fact]
    public void Render_InParallel_EveryLabelIsItsOwn()
    {
        var texts = Enumerable.Range(0, 40).AsParallel().Select(i => (i, Text(StoredParcels.Sample() with { SenderOrders = $"ORDER-{i:000}" }))).ToList();

        texts.Should().AllSatisfy(t => t.Item2.Should().Contain($"ORDER-{t.i:000}"));
    }

    [Fact]
    public void StoredParcel_ToString_HidesPersonalData() =>
        StoredParcels.Sample().ToString().Should().Contain("PA00000010016").And.NotContain("Gżegżółka").And.NotContain("500600700");

    /// <summary>The filled rectangles in the barcode's band → modules of 0.5 mm → a Code 128 reader.</summary>
    private static string? ReadBars(IEnumerable<UglyToad.PdfPig.Graphics.PdfPath> paths)
    {
        const double module = 0.5 / 25.4 * 72;
        const double height = 20 / 25.4 * 72;
        var bars = paths.Where(p => p.IsFilled).Select(p => p.GetBoundingRectangle()).OfType<PdfRectangle>()
            .Where(b => Math.Abs(b.Height - height) < 0.5).OrderBy(b => b.Left).ToList();
        var left = bars[0].Left;
        const int quiet = 10;
        var row = new BitArray((int)Math.Round((bars[^1].Right - left) / module) + 2 * quiet);
        foreach (var bar in bars)
        {
            var end = quiet + (int)Math.Round((bar.Right - left) / module);
            for (var i = quiet + (int)Math.Round((bar.Left - left) / module); i < end; i++)
            {
                row[i] = true;
            }
        }
        return new Code128Reader().decodeRow(0, row, null)?.Text;
    }
}
