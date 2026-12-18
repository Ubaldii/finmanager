using FinancialManagement.Services;

namespace FinancialManagement.Tests;

public class PriceServiceTests
{
    [Theory]
    [InlineData("Apple Inc.", "APPLE")]
    [InlineData("ASML Holding N.V.", "ASML")]
    [InlineData("Microsoft Corporation", "MICROSOF")]
    public void SuggestTicker_UsesTheFirstWordOfTheName(string name, string expected) =>
        Assert.Equal(expected, PriceService.SuggestTicker(name));
}
