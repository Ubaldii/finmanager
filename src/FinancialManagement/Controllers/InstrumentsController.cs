using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class InstrumentsController(AppDbContext db, PriceService priceService, IConfiguration config) : Controller
{
    public async Task<IActionResult> Index()
    {
        var instruments = await db.Instruments
            .Include(i => i.Trades)
            .OrderBy(i => i.Ticker)
            .ToListAsync();

        var prices = await priceService.GetLatestPricesAsync(instruments.Select(i => i.Id));

        var positions = instruments
            .Select(i => PortfolioCalculator.Calculate(i, i.Trades, prices[i.Id]?.Price))
            .ToList();

        ViewBag.Prices = prices;
        ViewBag.TradingViewBaseUrl = config["TradingView:BaseUrl"] ?? "https://www.tradingview.com/";
        return View(positions);
    }

    public IActionResult Create() => View(new Instrument());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Instrument model)
    {
        if (!ModelState.IsValid) return View(model);
        model.CreatedAt = DateTime.UtcNow;
        db.Instruments.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Strumento {model.Ticker} aggiunto.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var instrument = await db.Instruments.FindAsync(id);
        if (instrument is null) return NotFound();
        return View(instrument);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Instrument model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) return View(model);
        db.Update(model);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Strumento {model.Ticker} aggiornato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var instrument = await db.Instruments.Include(i => i.Trades).Include(i => i.PriceSnapshots).FirstOrDefaultAsync(i => i.Id == id);
        if (instrument is null) return NotFound();
        db.Instruments.Remove(instrument);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Strumento {instrument.Ticker} eliminato.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Details(int id)
    {
        var instrument = await db.Instruments
            .Include(i => i.Trades)
            .Include(i => i.PriceSnapshots)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (instrument is null) return NotFound();

        var prices = await priceService.GetLatestPricesAsync([id]);
        var position = PortfolioCalculator.Calculate(instrument, instrument.Trades, prices[id]?.Price);

        var history = instrument.PriceSnapshots
            .Where(p => p.FetchedAt >= DateTime.UtcNow.AddDays(-14))
            .OrderBy(p => p.FetchedAt)
            .ToList();

        ViewBag.Position = position;
        ViewBag.History = history;
        return View(instrument);
    }
}
