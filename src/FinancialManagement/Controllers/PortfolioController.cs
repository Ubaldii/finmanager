using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class PortfolioController(AppDbContext db, PriceService priceService) : Controller
{
    public async Task<IActionResult> Index()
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

        ViewBag.LastPriceUpdate = await db.PriceSnapshots
            .OrderByDescending(p => p.FetchedAt)
            .Select(p => (DateTime?)p.FetchedAt)
            .FirstOrDefaultAsync();

        return View(positions);
    }

    [HttpPost]
    public async Task<IActionResult> UpdatePrices()
    {
        var (updated, failed, message) = await priceService.UpdateAllPricesAsync();
        return Json(new { success = failed == 0, message, updated, failed });
    }
}
