using FinancialManagement.ModelBinding;

namespace FinancialManagement.Tests;

public class DecimalModelBinderTests
{
    [Theory]
    [InlineData("113.85", 113.85)]
    [InlineData("113,85", 113.85)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("-2,5", -2.5)]
    [InlineData("0", 0)]
    public void Parses_DotOrComma(string text, double expected)
    {
        Assert.True(DecimalModelBinder.TryParse(text, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12€")]
    [InlineData("")]
    public void Rejects_NonNumbers(string text)
    {
        Assert.False(DecimalModelBinder.TryParse(text, out _));
    }
}
