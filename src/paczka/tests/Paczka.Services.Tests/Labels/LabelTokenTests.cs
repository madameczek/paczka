using Paczka.Services.Labels.Domain;

namespace Paczka.Services.Tests.Labels;

public sealed class LabelTokenTests
{
    [Fact]
    public void New_ManyTokens_WellFormedAndAllDifferent()
    {
        var tokens = Enumerable.Range(0, 1000).Select(_ => LabelToken.New()).ToList();

        tokens.Should().OnlyHaveUniqueItems();
        tokens.Should().AllSatisfy(t => LabelToken.IsWellFormed(t).Should().BeTrue());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAA")]   // 21
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAA")] // 23
    [InlineData("AAAAAAAAAAAAAAAAAAAAA ")]  // SQL Server ignores trailing spaces when it compares
    [InlineData("AAAAAAAAAAAAAAAAAAAAA+")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAŻ")]
    public void IsWellFormed_AnythingElse_False(string? token) => LabelToken.IsWellFormed(token).Should().BeFalse();
}
