using Paczka.Services.Labels.Domain;

namespace Paczka.Services.Tests.Labels;

/// <summary>The same numbers are checked against the computed column in db/tests/procs_test.sql.</summary>
public sealed class ParcelNumberFormatTests
{
    [Theory]
    [InlineData("PA00000000017")]
    [InlineData("PA00000010016")]
    [InlineData("PA00025000016")]
    [InlineData("PA21470000000")] // check digit 0
    public void IsValid_NumbersOfTheDatabase_True(string number) => ParcelNumberFormat.IsValid(number).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pa00000010016")]
    [InlineData("PA0000001001")]
    [InlineData("PA00000010106")] // two digits swapped (GS1 mod-10 misses only neighbours that differ by 5)
    [InlineData("PA0000001001٦")] // a non-ASCII digit
    public void IsValid_Malformed_False(string? number) => ParcelNumberFormat.IsValid(number).Should().BeFalse();
}
