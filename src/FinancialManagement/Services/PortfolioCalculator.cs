using FinancialManagement.Models;
using FinancialManagement.ViewModels;

namespace FinancialManagement.Services;

public static class PortfolioCalculator
{
    public static PositionViewModel Calculate(Instrument instrument, IEnumerable<Trade> trades, decimal? currentPrice)
    {
        var buys = trades.Where(t => t.Direction == TradeDirection.Buy).ToList();
        var sells = trades.Where(t => t.Direction == TradeDirection.Sell).ToList();

        decimal totalBoughtQty = buys.Sum(t => t.Quantity);
        decimal totalInvested = buys.Sum(t => t.EntryPrice * t.Quantity);
        decimal pmc = totalBoughtQty > 0 ? totalInvested / totalBoughtQty : 0;

        decimal totalSoldQty = sells.Sum(t => t.Quantity);
        decimal openQty = totalBoughtQty - totalSoldQty;

        decimal currentInvested = pmc * openQty;
        decimal currentValue = currentPrice.HasValue ? currentPrice.Value * openQty : 0;
        decimal unrealizedPnl = currentPrice.HasValue ? currentValue - currentInvested : 0;
        decimal unrealizedPnlPct = currentInvested > 0 && currentPrice.HasValue
            ? unrealizedPnl / currentInvested * 100
            : 0;

        decimal realizedPnl = sells.Sum(t => (t.ExitPrice ?? t.EntryPrice) * t.Quantity) - pmc * totalSoldQty;

        return new PositionViewModel
        {
            Instrument = instrument,
            PMC = pmc,
            OpenQuantity = openQty,
            CurrentPrice = currentPrice,
            CurrentInvested = currentInvested,
            CurrentValue = currentValue,
            UnrealizedPnl = unrealizedPnl,
            UnrealizedPnlPct = unrealizedPnlPct,
            RealizedPnl = realizedPnl,
            TotalBoughtQty = totalBoughtQty,
        };
    }
}
