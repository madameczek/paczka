using Paczka.Contracts;

namespace Paczka.Contracts.Tests;

/// <summary>Same behaviour as DB collation Polish_100_CI_AS (arch §1.3).</summary>
public sealed class CityComparerTests
{
    [Theory]
    [InlineData("warszawa", "Warszawa")]
    [InlineData("BYDGOSZCZ", "Bydgoszcz")]
    [InlineData("ŁÓDŹ", "Łódź")]
    public void Equals_CaseDiffers_Equal(string a, string b) => CityComparer.Instance.Equals(a, b).Should().BeTrue();

    [Theory]
    [InlineData("Lodz", "Łódź")]
    [InlineData("Poznan", "Poznań")]
    public void Equals_AccentsDiffer_NotEqual(string a, string b) => CityComparer.Instance.Equals(a, b).Should().BeFalse();

    [Fact]
    public void Order_PolishAlphabet_ŁAfterLAndŚAfterS()
    {
        string[] cities = ["Łódź", "Sopot", "Lublin", "Śrem", "Zabrze"];

        cities.Order(CityComparer.Instance).Should().Equal("Lublin", "Łódź", "Sopot", "Śrem", "Zabrze");
    }
}
