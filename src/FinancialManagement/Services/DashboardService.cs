using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class DashboardService(AppDbContext db, PriceService priceService)
{
    public async Task<DashboardViewModel> GetIndexAsync()
    {
        var instruments = await db.Instruments
            .Include(i => i.Trades)
            .ToListAsync();

        var prices = await priceService.GetLatestPricesAsync(instruments.Select(i => i.Id));

        var positions = instruments
            .Where(i => i.Trades.Any(t => t.Direction == TradeDirection.Buy))
            .Select(i => PortfolioCalculator.Calculate(i, i.Trades, prices[i.Id]?.Price))
            .Where(p => p.OpenQuantity > 0)
            .ToList();

        var recentTrades = await db.Trades
            .Include(t => t.Instrument)
            .OrderByDescending(t => t.EntryDate)
            .Take(5)
            .ToListAsync();

        var lastUpdate = await db.PriceSnapshots
            .OrderByDescending(p => p.FetchedAt)
            .Select(p => (DateTime?)p.FetchedAt)
            .FirstOrDefaultAsync();

        return new DashboardViewModel
        {
            TotalInvested = positions.Sum(p => p.CurrentInvested),
            TotalCurrentValue = positions.Sum(p => p.CurrentValue),
            TotalUnrealizedPnl = positions.Sum(p => p.UnrealizedPnl),
            Positions = positions,
            RecentTrades = recentTrades,
            LastPriceUpdate = lastUpdate,
        };
    }

    public async Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdatePricesAsync()
    {
        return await priceService.UpdateAllPricesAsync();
    }
}
