using FinancialManagement.Models;
using FinancialManagement.Services;

namespace FinancialManagement.Tests;

public class PortfolioCalculatorTests
{
    private static readonly Instrument Etf = new() { Id = 1, Ticker = "TEST", Name = "Test ETF", Type = InstrumentType.ETF };

    private static Trade Buy(decimal price, decimal qty) =>
        new() { InstrumentId = 1, Direction = TradeDirection.Buy, EntryPrice = price, Quantity = qty };

    private static Trade Sell(decimal price, decimal qty) =>
        new() { InstrumentId = 1, Direction = TradeDirection.Sell, EntryPrice = price, Quantity = qty };

    [Fact]
    public void AveragePrice_IsWeightedByQuantity()
    {
        var position = PortfolioCalculator.Calculate(Etf, [Buy(100m, 10m), Buy(200m, 30m)], currentPrice: null);

        Assert.Equal(175m, position.PMC);
        Assert.Equal(40m, position.OpenQuantity);
        Assert.Equal(7000m, position.CurrentInvested);
    }

    [Fact]
    public void UnrealizedPnl_UsesCurrentPrice()
    {
        var position = PortfolioCalculator.Calculate(Etf, [Buy(100m, 10m)], currentPrice: 110m);

        Assert.Equal(1100m, position.CurrentValue);
        Assert.Equal(100m, position.UnrealizedPnl);
        Assert.Equal(10m, position.UnrealizedPnlPct);
    }

    [Fact]
    public void WithoutPrice_ValueAndPnlAreZero()
    {
        var position = PortfolioCalculator.Calculate(Etf, [Buy(100m, 10m)], currentPrice: null);

        Assert.Equal(0m, position.CurrentValue);
        Assert.Equal(0m, position.UnrealizedPnl);
        Assert.Equal(0m, position.UnrealizedPnlPct);
    }

    [Fact]
    public void Sell_ReducesOpenQuantityAndRealizesPnl()
    {
        var position = PortfolioCalculator.Calculate(Etf, [Buy(100m, 10m), Sell(130m, 4m)], currentPrice: 120m);

        Assert.Equal(6m, position.OpenQuantity);
        Assert.Equal(600m, position.CurrentInvested);
        Assert.Equal(120m, position.RealizedPnl);   // 4 × (130 − 100)
        Assert.Equal(120m, position.UnrealizedPnl); // 6 × (120 − 100)
    }

    [Fact]
    public void NoTrades_GivesEmptyPosition()
    {
        var position = PortfolioCalculator.Calculate(Etf, [], currentPrice: 50m);

        Assert.Equal(0m, position.PMC);
        Assert.Equal(0m, position.OpenQuantity);
        Assert.Equal(0m, position.UnrealizedPnlPct);
    }

    [Fact]
    public void Fees_RaiseTheCostAndLowerTheRealizedGain()
    {
        var buy = Buy(100m, 10m); buy.Fee = 10m;
        var sell = Sell(120m, 5m); sell.Fee = 1m;

        var position = PortfolioCalculator.Calculate(Etf, [buy, sell], currentPrice: 101m);

        Assert.Equal(101m, position.PMC);
        Assert.Equal(505m, position.CurrentInvested);
        Assert.Equal(0m, position.UnrealizedPnl);
        Assert.Equal(94m, position.RealizedPnl); // 5 × (120 − 101) − 1
    }

    [Fact]
    public void AveragePrice_IsProgressive_ASellDoesNotDiluteLaterBuys()
    {
        var b1 = Buy(100m, 10m); b1.EntryDate = new DateTime(2026, 1, 1);
        var s1 = Sell(120m, 5m); s1.EntryDate = new DateTime(2026, 2, 1);
        var b2 = Buy(130m, 5m); b2.EntryDate = new DateTime(2026, 3, 1);

        // Passati in disordine: conta la data.
        var position = PortfolioCalculator.Calculate(Etf, [b2, s1, b1], currentPrice: null);

        Assert.Equal(115m, position.PMC); // (5 × 100 + 5 × 130) / 10
        Assert.Equal(10m, position.OpenQuantity);
        Assert.Equal(100m, position.RealizedPnl);
    }
}
