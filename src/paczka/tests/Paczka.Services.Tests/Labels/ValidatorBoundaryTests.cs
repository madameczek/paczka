using Paczka.Contracts;
using Paczka.Services.Labels.Core;
using Paczka.Tests.Common;

namespace Paczka.Services.Tests.Labels;

/// <summary>
/// Values that only the REST DTO rules block can reach the command from another caller – the validator
/// must answer with a business code, never crash.
/// </summary>
public sealed class ValidatorBoundaryTests
{
    private static string? FirstCode(LabelRequest request) =>
        new CreateLabelValidator().Validate(new CreateLabelCommand(request, Guid.NewGuid())).Errors.FirstOrDefault()?.ErrorCode;

    private static LabelRequest Sample => TestData.SampleLabelRequest();

    [Theory]
    [InlineData("9999.99", null)]               // 999 999 grosze – the largest
    [InlineData("0.01", null)]
    [InlineData("10000", "COD_AMOUNT_INVALID")]                // 7 digits
    [InlineData("79228162514264337593543950335", "COD_AMOUNT_INVALID")] // decimal.MaxValue: no overflow
    [InlineData("-5", "COD_AMOUNT_INVALID")]                   // negative
    [InlineData("0", "COD_AMOUNT_ZERO")]
    [InlineData("23.105", "COD_AMOUNT_INVALID")]               // not a whole number of grosze
    public void Cod_Boundaries(string pln, string? code) =>
        FirstCode(Sample with { CashOnDeliveryAmount = decimal.Parse(pln, System.Globalization.CultureInfo.InvariantCulture), TransferDescription = "x" })
            .Should().Be(code);

    [Theory]
    [InlineData("0", null)]
    [InlineData("999999", null)]
    [InlineData("1000000", "DECLARED_VALUE_INVALID")]
    [InlineData("79228162514264337593543950335", "DECLARED_VALUE_INVALID")] // would overflow the conversion to whole PLN
    public void PackValue_Boundaries(string pln, string? code) =>
        FirstCode(Sample with { PackValue = decimal.Parse(pln, System.Globalization.CultureInfo.InvariantCulture) }).Should().Be(code);

    [Fact]
    public void Fields_OnlyWhitespace_CountAsMissing()
    {
        FirstCode(Sample with { PointCode = "   " }).Should().Be("POINT_REQUIRED");
        FirstCode(Sample with { Sender = Sample.Sender with { City = " " } }).Should().Be("SENDER_CITY_REQUIRED");
        FirstCode(Sample with { Recipient = Sample.Recipient with { PhoneNumber = "\t" } }).Should().Be("RECIPIENT_PHONE_REQUIRED");
    }

    [Fact]
    public void Parties_Missing_NameCodes()
    {
        FirstCode(Sample with { Recipient = null! }).Should().Be("RECIPIENT_NAME_REQUIRED");
        FirstCode(Sample with { Sender = null! }).Should().Be("SENDER_NAME_REQUIRED");
    }

    [Fact]
    public void Field_LongerThanItsColumn_OurCodeNotADatabaseError() =>
        FirstCode(Sample with { Recipient = Sample.Recipient with { FirstName = new string('a', 51) } }).Should().Be("TOO_LONG");

    [Theory]
    [InlineData("٥٠٠٦٠٠٧٠٠")] // Arabic-Indic digits: would become ? in the VARCHAR column
    [InlineData("abc")]
    public void Phone_NonAsciiOrLetters_Invalid(string phone) =>
        FirstCode(Sample with { Recipient = Sample.Recipient with { PhoneNumber = phone } }).Should().Be("RECIPIENT_PHONE_INVALID");
}
