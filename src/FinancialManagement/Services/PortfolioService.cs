using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PortfolioService(AppDbContext db, PriceService priceService)
{
    public Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdatePricesAsync() =>
        priceService.UpdateAllPricesAsync();

    public async Task<PortfolioIndexViewModel> GetIndexAsync()
    {
        var instruments = await db.Instruments
            .Include(i => i.Trades)
            .OrderBy(i => i.Ticker)
            .ToListAsync();

        var prices = await priceService.GetLatestPricesAsync(instruments.Select(i => i.Id));

        var positions = instruments
            .Where(i => i.Trades.Any(t => t.Direction == TradeDirection.Buy))
            .Select(i => PortfolioCalculator.Calculate(i, i.Trades, prices[i.Id]?.Price))
            .Where(p => p.OpenQuantity > 0 || p.TotalBoughtQty > 0)
            .OrderByDescending(p => p.CurrentValue > 0 ? p.CurrentValue : p.CurrentInvested)
            .ToList();

        var lastPriceUpdate = await db.PriceSnapshots
            .OrderByDescending(p => p.FetchedAt)
            .Select(p => (DateTime?)p.FetchedAt)
            .FirstOrDefaultAsync();

        return new PortfolioIndexViewModel
        {
            Positions = positions,
            LastPriceUpdate = lastPriceUpdate
        };
    }
}
