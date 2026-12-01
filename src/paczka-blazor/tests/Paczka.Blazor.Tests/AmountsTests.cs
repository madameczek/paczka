using Paczka.Blazor.Core;

namespace Paczka.Blazor.Tests;

public sealed class AmountsTests
{
    [Theory]
    [InlineData("1000", 1000)]
    [InlineData("10.50", 10.5)]
    [InlineData("10,50", 10.5)]
    [InlineData(" 1 000,5 ", 1000.5)]
    [InlineData("-5", -5)]
    [InlineData("1234.567", 1234.567)]
    public void TryParse_PlainNumber_ReturnsAmount(string text, double expected)
    {
        Amounts.TryParse(text, out var amount).Should().BeTrue();
        amount.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_Empty_ReturnsNoAmount(string? text)
    {
        Amounts.TryParse(text, out var amount).Should().BeTrue();
        amount.Should().BeNull();
    }

    [Theory]
    [InlineData("1,000")]
    [InlineData("1.000")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("1,")]
    [InlineData(".5")]
    [InlineData("--5")]
    [InlineData("5-")]
    [InlineData("1e3")]
    [InlineData("٣")]
    [InlineData("99999999999999999999999999999999999")]
    public void TryParse_NotAPlainNumber_IsRejected(string text) => Amounts.TryParse(text, out _).Should().BeFalse();
}
