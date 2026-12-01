using Paczka.Blazor.Core;
using Paczka.Blazor.Labels;
using Paczka.Contracts;

namespace Paczka.Blazor.Tests;

public sealed class LabelFormTests
{
    private static Point APoint(bool cod = true) => new() { PointCode = "ZZ-900001", PointId = 1, City = "Testowo", CashOnDelivery = cod, Available = true };

    private static void Fill(LabelForm form)
    {
        form.Point = APoint();
        (form.Sender.FirstName, form.Sender.LastName, form.Sender.Email, form.Sender.PhoneNumber) = ("Anna", "Nadawcza", "a@example.com", "500600701");
        (form.Sender.StreetName, form.Sender.BuildingNumber, form.Sender.City, form.Sender.PostCode) = ("Polna", "1", "Warszawa", "00-624");
        (form.Recipient.CompanyName, form.Recipient.PhoneNumber) = ("Test", "500600700");
        (form.Terms, form.Privacy) = (true, true);
    }

    private static LabelForm Filled()
    {
        var form = new LabelForm();
        Fill(form);
        return form;
    }

    [Fact]
    public void Validate_FilledForm_HasNoErrors() => Filled().Validate().Should().BeEmpty();

    [Fact]
    public void Validate_EmptyForm_ReportsEveryRequiredField() =>
        new LabelForm().Validate().Keys.Should().BeEquivalentTo(
            "pointCode", "terms", "privacy", "recipient.firstName", "recipient.phoneNumber",
            "sender.firstName", "sender.email", "sender.phoneNumber", "sender.streetName", "sender.buildingNumber", "sender.city", "sender.postCode");

    [Fact]
    public void Validate_EveryPossibleErrorPath_IsAField() =>
        new LabelForm().Validate().Keys.Where(k => !LabelForm.Paths.Contains(k)).Should().BeEmpty();

    [Theory]
    [InlineData("", Key.ErrorRequired)]
    [InlineData("abc", Key.ErrorNumber)]
    [InlineData("1,234", Key.ErrorNumber)]
    [InlineData("10000000", Key.ErrorRange)]
    [InlineData("-1", Key.ErrorRange)]
    [InlineData("1000.555", Key.ErrorDecimals)]
    public void Validate_WrongPackValue_IsReported(string value, string key)
    {
        var form = Filled();
        form.PackValue = value;
        form.Validate().Should().Equal(new Dictionary<string, Message> { ["packValue"] = new(key) });
    }

    [Theory]
    [InlineData("0", Key.ErrorRange)]
    [InlineData("10000", Key.ErrorRange)]
    [InlineData("1234.567", Key.ErrorDecimals)]
    [InlineData("x", Key.ErrorNumber)]
    public void Validate_WrongCodAmount_IsReported(string value, string key)
    {
        var form = Filled();
        (form.CashOnDeliveryAmount, form.TransferDescription) = (value, "T");
        form.Validate().Should().Equal(new Dictionary<string, Message> { ["cashOnDeliveryAmount"] = new(key) });
    }

    [Fact]
    public void Validate_CodAtAPointWithoutIt_IsReported()
    {
        var form = Filled();
        (form.Point, form.CashOnDeliveryAmount, form.TransferDescription) = (APoint(cod: false), "45,50", "T");
        form.Validate().Should().Equal(new Dictionary<string, Message> { ["cashOnDeliveryAmount"] = new(Key.ErrorCodUnavailable) });
    }

    [Fact]
    public void Validate_CodWithoutTransferDescription_IsReported()
    {
        var form = Filled();
        (form.CashOnDeliveryAmount, form.TransferDescription) = ("45,50", "  ");
        form.Validate().Should().Equal(new Dictionary<string, Message> { ["transferDescription"] = new(Key.ErrorTransferDescription) });
    }

    [Fact]
    public void Validate_FirstNameOnly_NeedsLastNameOrCompany()
    {
        var form = Filled();
        form.Sender.LastName = " ";
        form.Validate().Should().Equal(new Dictionary<string, Message> { ["sender.firstName"] = new(Key.ErrorNameOrCompany) });
    }

    [Fact]
    public void ToRequest_TextsAreTrimmedAndEmptyOnesNull()
    {
        var form = Filled();
        (form.Sender.FirstName, form.OrderReference, form.CashOnDeliveryAmount) = (" Anna ", "  ", "12,34");
        var request = form.ToRequest();
        request.Sender.FirstName.Should().Be("Anna");
        request.OrderReference.Should().BeNull();
        request.CashOnDeliveryAmount.Should().Be(12.34m);
    }

    [Fact]
    public void Error_UntouchedField_IsHiddenUntilTouchedOrAllShown()
    {
        var state = new LabelFormState();
        state.Error("sender.email").Should().BeNull();

        state.Touch("sender.email");
        state.Error("sender.email").Should().Be(new Message(Key.ErrorRequired));
        state.Error("sender.city").Should().BeNull();

        state.ShowAll();
        state.Error("sender.city").Should().Be(new Message(Key.ErrorRequired));
    }

    [Fact]
    public void Error_FromTheServer_DisappearsWhenItsFieldChanges()
    {
        var state = new LabelFormState();
        Fill(state.Form);
        state.SetServerError("sender.email", new Message(Key.ErrorSenderEmail));

        state.Changed("sender.city");
        state.Error("sender.email").Should().Be(new Message(Key.ErrorSenderEmail));

        state.Changed("sender.email");
        state.Error("sender.email").Should().BeNull();
    }

    [Fact]
    public void Changed_AnyField_RevalidatesAndTellsThePage()
    {
        var state = new LabelFormState();
        var edited = 0;
        state.Edited += () => edited++;
        state.IsValid.Should().BeFalse();

        Fill(state.Form);
        state.Changed();

        state.IsValid.Should().BeTrue();
        edited.Should().Be(1);
    }

    [Fact]
    public void LabelState_WrittenLabel_IsReadBackOnlyForItsParcel()
    {
        var label = new LabelResponse("PA00000000017", "token", 13.9m, [1, 2, 3], "ZZ-900001", 1);
        var written = LabelState.Write(label);

        LabelState.Read(written, "PA00000000017").Should().BeEquivalentTo(label);
        LabelState.Read(written, "PA00000000024").Should().BeNull();
        LabelState.Read("not json", "PA00000000017").Should().BeNull();
        LabelState.Read(null, "PA00000000017").Should().BeNull();
    }

    [Fact]
    public void Texts_BothLanguages_HaveTheSameKeysAndPlaceholders()
    {
        Texts.En.Keys.Should().BeEquivalentTo(Texts.Pl.Keys);
        Texts.Pl.Count.Should().BeGreaterThan(100);
        foreach (var key in Texts.Pl.Keys)
        {
            Placeholders(Texts.En[key]).Should().BeEquivalentTo(Placeholders(Texts.Pl[key]), key);
        }

        static IEnumerable<string> Placeholders(string text) =>
            System.Text.RegularExpressions.Regex.Matches(text, @"\{\w+\}").Select(m => m.Value);
    }
}
