using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class PacController(AppDbContext db, PriceService priceService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var instruments = await db.Instruments.Include(i => i.Trades).OrderBy(i => i.Ticker).ToListAsync();
        var prices = await priceService.GetLatestPricesAsync(instruments.Select(i => i.Id));

        var items = instruments.Select(i =>
        {
            var pos = PortfolioCalculator.Calculate(i, i.Trades, prices[i.Id]?.Price);
            return new PacItemViewModel
            {
                InstrumentId = i.Id,
                Ticker = i.Ticker,
                Name = i.Name,
                Currency = i.Currency,
                Weight = 1,
                CurrentPrice = prices[i.Id]?.Price,
                PMC = pos.PMC,
                AllocatedAmount = 0,
            };
        }).ToList();

        return View(new PacCalculatorViewModel { Items = items });
    }

    [HttpPost]
    public async Task<IActionResult> SaveTrades([FromBody] SavePacRequest request)
    {
        if (request.Trades is null || request.Trades.Count == 0)
            return Json(new { success = false, message = "Nessun trade da salvare." });

        foreach (var t in request.Trades)
        {
            if (t.InstrumentId <= 0 || t.Quantity <= 0 || t.Price <= 0) continue;
            db.Trades.Add(new Trade
            {
                InstrumentId = t.InstrumentId,
                Direction = TradeDirection.Buy,
                EntryPrice = t.Price,
                Quantity = t.Quantity,
                EntryDate = DateTime.Today,
                CreatedAt = DateTime.UtcNow,
                Notes = "PAC",
            });
        }

        await db.SaveChangesAsync();
        return Json(new { success = true, message = $"{request.Trades.Count} trade salvati." });
    }
}

public class SavePacRequest
{
    public List<PacTradeItem> Trades { get; set; } = [];
}

public class PacTradeItem
{
    public int InstrumentId { get; set; }
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }
}
