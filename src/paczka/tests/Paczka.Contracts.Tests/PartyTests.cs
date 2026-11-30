using Paczka.Tests.Common;

namespace Paczka.Contracts.Tests;

public sealed class PartyTests
{
    [Fact]
    public void ToString_SampleParty_HidesPersonalData()
    {
        var request = TestData.SampleLabelRequest();

        var text = request.ToString();

        text.Should().NotContainAny("Jan", "Testowy", "odbiorca.test@example.com", "500600700", "Międzyborska", "Nadawcza");
        text.Should().Contain("personal data hidden");
    }
}
