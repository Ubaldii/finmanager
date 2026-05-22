using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class DashboardController(AppDbContext db, PriceService priceService) : Controller
{
    public async Task<IActionResult> Index()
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

        var vm = new DashboardViewModel
        {
            TotalInvested = positions.Sum(p => p.CurrentInvested),
            TotalCurrentValue = positions.Sum(p => p.CurrentValue),
            TotalUnrealizedPnl = positions.Sum(p => p.UnrealizedPnl),
            Positions = positions,
            RecentTrades = recentTrades,
            LastPriceUpdate = lastUpdate,
        };

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> UpdatePrices()
    {
        var (updated, failed, message) = await priceService.UpdateAllPricesAsync();
        return Json(new { success = failed == 0, message, updated, failed });
    }
}
