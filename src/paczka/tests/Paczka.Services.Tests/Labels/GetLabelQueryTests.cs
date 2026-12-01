using Paczka.Services.Labels.Core;
using Paczka.Tests.Common;

namespace Paczka.Services.Tests.Labels;

public sealed class GetLabelQueryTests
{
    private readonly IParcelStore _store = Substitute.For<IParcelStore>();
    private readonly ILabelPdfRenderer _pdf = Substitute.For<ILabelPdfRenderer>();

    private GetLabelQuery Query => new(_store, _pdf);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public GetLabelQueryTests()
    {
        _store.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(StoredParcels.Sample() with { PackPriceGrosze = 1190 });
        _pdf.Render(Arg.Any<StoredParcel>()).Returns([7]);
    }

    [Fact]
    public async Task HandleAsync_KnownNumber_TheSameLabelWithoutSavingAnything()
    {
        var label = await Query.HandleAsync("PA00000010016", StoredParcels.Token, Ct);

        label.Should().BeEquivalentTo(new { ParcelNumber = "PA00000010016", PriceGrosze = 1190, PointCode = "ZZ-900001", PointId = 900001 });
        label!.Pdf.Should().Equal(7);
        await _store.DidNotReceive().SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("PA00000099998")]   // well-formed, not in the DB
    [InlineData("1234")]            // too short
    [InlineData("XX00000010016")]   // not PA…
    [InlineData("PA00000010017")]   // wrong check digit
    [InlineData("PA000000100O6")]   // a letter
    [InlineData("PA+0000010016")]   // a sign
    public async Task HandleAsync_UnknownOrMalformed_Null(string number)
    {
        (await Query.HandleAsync(number, StoredParcels.Token, Ct)).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrstuv")] // well-formed, wrong
    public async Task HandleAsync_MissingOrWrongToken_Null(string? token) =>
        (await Query.HandleAsync("PA00000010016", token, Ct)).Should().BeNull();
}
