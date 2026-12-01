using Paczka.Contracts;
using Paczka.Services.Labels.Core;
using Paczka.Services.Labels.Domain;
using Paczka.Tests.Common;

namespace Paczka.Services.Tests.Labels;

/// <summary>The command against the error-case table: input → code and message.</summary>
public sealed class CreateLabelHandlerTests
{
    private readonly IParcelStore _store = Substitute.For<IParcelStore>();
    private readonly ILabelPdfRenderer _pdf = Substitute.For<ILabelPdfRenderer>();

    private CreateLabelHandler Handler => new(new CreateLabelValidator(), _store, _pdf);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public CreateLabelHandlerTests()
    {
        _store.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>())
            .Returns(Shared.Core.Result<SavedParcel>.Success(new SavedParcel("PA00000010016", StoredParcels.Token)));
        _store.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(StoredParcels.Sample());
        _pdf.Render(Arg.Any<StoredParcel>()).Returns([1, 2, 3]);
    }

    public static TheoryData<string> Cases => [.. ErrorCases.Ids()];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task HandleAsync_ErrorCase_ExpectedCodeAndMessage(string id)
    {
        var errorCase = ErrorCases.Get(id);

        var result = await Handler.HandleAsync(new CreateLabelCommand(errorCase.Request(), StoredParcels.Key), Ct);

        if (errorCase.Code is null)
        {
            result.IsSuccess.Should().BeTrue(errorCase.ToString());
        }
        else
        {
            result.Error.Should().Be(new Shared.Core.Error(errorCase.Code, errorCase.Message!), errorCase.ToString());
            await _store.DidNotReceive().SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>());
        }
    }

    [Theory]
    [InlineData(BoxSize.S, 1190)]
    [InlineData(BoxSize.M, 1390)]
    [InlineData(BoxSize.L, 1690)]
    public async Task HandleAsync_BoxSize_PriceOfTheSizeCard(BoxSize size, int grosze)
    {
        var result = await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest() with { BoxSize = size }, StoredParcels.Key), Ct);

        await _store.Received(1).SaveAsync(Arg.Is<ParcelToSave>(p => p.PackPriceGrosze == grosze), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_Valid_SavesInDbUnitsAndReturnsTheParcel()
    {
        var request = TestData.SampleLabelRequest() with { PackValue = 99.20m, CashOnDeliveryAmount = 23.10m, TransferDescription = "Order 1" };

        var result = await Handler.HandleAsync(new CreateLabelCommand(request, StoredParcels.Key, PackPaid: true), Ct);

        result.Value.Should().BeEquivalentTo(new { ParcelNumber = "PA00000010016", StoredParcels.Token, PriceGrosze = 1390, PricePln = 13.90m, PointCode = "ZZ-900001", PointId = 900001 });
        result.Value.Pdf.Should().Equal(1, 2, 3);
        await _store.Received(1).SaveAsync(
            Arg.Is<ParcelToSave>(p => p.PackValuePln == 100 && p.CodAmountGrosze == 2310 && p.PackPaid), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_Valid_LabelIsMadeFromTheStoredRow()
    {
        var stored = StoredParcels.Sample() with { PointCity = "Sopot" };
        _store.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(stored);

        await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest(), StoredParcels.Key), Ct);

        _pdf.Received(1).Render(stored);
    }

    [Theory]
    [InlineData("POINT_NOT_FOUND", "The pick-up point does not exist.")]
    [InlineData("COD_NOT_AVAILABLE", "The pick-up point does not offer cash on delivery.")]
    public async Task HandleAsync_StoreRefuses_ItsCodeAndMessage(string code, string message)
    {
        ErrorCodes.MessageFor(code).Should().Be(message);
        _store.SaveAsync(Arg.Any<ParcelToSave>(), Arg.Any<CancellationToken>()).Returns(Shared.Core.Result<SavedParcel>.Failure(code, message));

        var result = await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest(), StoredParcels.Key), Ct);

        result.Error.Should().Be(new Shared.Core.Error(code, message));
        _pdf.DidNotReceive().Render(Arg.Any<StoredParcel>());
    }

    [Fact]
    public async Task HandleAsync_RepeatedKey_ThePriceOfTheStoredParcel()
    {
        _store.GetAsync("PA00000010016", StoredParcels.Token, Arg.Any<CancellationToken>()).Returns(StoredParcels.Sample() with { PackPriceGrosze = 999 });

        var result = await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest(), StoredParcels.Key), Ct);

        result.Value.PriceGrosze.Should().Be(999);
    }

    [Fact]
    public async Task HandleAsync_KeyAndHash_SameDataSameHash_OtherDataOtherHash_NewTokenEachTime()
    {
        var saved = new List<ParcelToSave>();
        await _store.SaveAsync(Arg.Do<ParcelToSave>(saved.Add), Arg.Any<CancellationToken>());
        saved.Clear();
        _store.ClearReceivedCalls();

        await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest(), StoredParcels.Key), Ct);
        await Handler.HandleAsync(new CreateLabelCommand(TestData.SampleLabelRequest(), StoredParcels.Key), Ct);
        await Handler.HandleAsync(new CreateLabelCommand(
            TestData.SampleLabelRequest() with { Recipient = TestData.SampleRecipient() with { LastName = "Inny" } }, StoredParcels.Key), Ct);

        saved.Should().HaveCount(3).And.OnlyContain(p => p.IdempotencyKey == StoredParcels.Key && p.RequestHash.Length == 32);
        saved[1].RequestHash.Should().Equal(saved[0].RequestHash);
        saved[2].RequestHash.Should().NotEqual(saved[0].RequestHash);
        saved.Select(p => p.NewLabelToken).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task HandleAsync_SeveralErrors_OnlyTheFirst()
    {
        var request = TestData.SampleLabelRequest() with
        {
            PointCode = "",
            Sender = TestData.SampleSender() with { Email = "" },
        };

        var result = await Handler.HandleAsync(new CreateLabelCommand(request, StoredParcels.Key), Ct);

        result.Error!.Code.Should().Be("POINT_REQUIRED");
    }

    [Fact]
    public void ErrorCodes_EveryCodeOfTheTable_HasTheSameMessageInTheCatalogue()
    {
        foreach (var errorCase in ErrorCases.All.Where(c => c.Code is not null))
        {
            ErrorCodes.MessageFor(errorCase.Code!).Should().Be(errorCase.Message, errorCase.ToString());
        }
    }
}
