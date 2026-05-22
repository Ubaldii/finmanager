using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class TradesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(string filter = "all")
    {
        var query = db.Trades.Include(t => t.Instrument).AsQueryable();

        query = filter switch
        {
            "open"   => query.Where(t => t.ExitPrice == null),
            "closed" => query.Where(t => t.ExitPrice != null),
            _        => query,
        };

        var trades = await query.OrderByDescending(t => t.EntryDate).ToListAsync();
        ViewBag.Filter = filter;
        return View(trades);
    }

    public async Task<IActionResult> Create(int? instrumentId)
    {
        await PopulateDropdowns(instrumentId);
        var trade = new Trade
        {
            EntryDate = DateTime.Today,
            Direction = TradeDirection.Buy,
            InstrumentId = instrumentId ?? 0,
        };
        return View(trade);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Trade model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model.InstrumentId);
            return View(model);
        }
        model.CreatedAt = DateTime.UtcNow;
        db.Trades.Add(model);
        await db.SaveChangesAsync();
        TempData["Success"] = "Trade registrato.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var trade = await db.Trades.FindAsync(id);
        if (trade is null) return NotFound();
        await PopulateDropdowns(trade.InstrumentId);
        return View(trade);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Trade model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model.InstrumentId);
            return View(model);
        }
        db.Update(model);
        await db.SaveChangesAsync();
        TempData["Success"] = "Trade aggiornato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var trade = await db.Trades.FindAsync(id);
        if (trade is null) return NotFound();
        db.Trades.Remove(trade);
        await db.SaveChangesAsync();
        TempData["Success"] = "Trade eliminato.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateDropdowns(int? selectedId)
    {
        var instruments = await db.Instruments.OrderBy(i => i.Ticker).ToListAsync();
        ViewBag.Instruments = new SelectList(instruments, "Id", "Ticker", selectedId);
    }
}
