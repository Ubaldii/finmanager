using FinancialManagement.Models;
using FinancialManagement.ViewModels;

namespace FinancialManagement.Services;

public static class PortfolioCalculator
{
    public static PositionViewModel Calculate(Instrument instrument, IEnumerable<Trade> trades, decimal? currentPrice)
    {
        var ordered = trades.OrderBy(t => t.EntryDate).ThenBy(t => t.Id).ToList();
        decimal totalBoughtQty = ordered.Where(t => t.Direction == TradeDirection.Buy).Sum(t => t.Quantity);

        // Costo medio ponderato progressivo, come i broker: ogni acquisto (commissioni comprese) aggiorna il prezzo
        // medio, ogni vendita toglie quote al prezzo medio del momento senza cambiarlo.
        decimal openQty = 0, openCost = 0, pmc = 0, realizedPnl = 0;
        foreach (var t in ordered)
        {
            if (t.Direction == TradeDirection.Buy)
            {
                openQty += t.Quantity;
                openCost += t.EntryPrice * t.Quantity + t.Fee;
                if (openQty > 0) pmc = openCost / openQty;
            }
            else
            {
                realizedPnl += (t.ExitPrice ?? t.EntryPrice) * t.Quantity - t.Fee - pmc * t.Quantity;
                openQty -= t.Quantity;
                openCost = pmc * Math.Max(openQty, 0);
            }
        }

        decimal currentInvested = pmc * openQty;
        decimal currentValue = currentPrice.HasValue ? currentPrice.Value * openQty : 0;
        decimal unrealizedPnl = currentPrice.HasValue ? currentValue - currentInvested : 0;
        decimal unrealizedPnlPct = currentInvested > 0 && currentPrice.HasValue
            ? unrealizedPnl / currentInvested * 100
            : 0;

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
