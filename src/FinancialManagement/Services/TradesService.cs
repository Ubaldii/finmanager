using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class TradesService(AppDbContext db, PriceService priceService)
{
    public Task<(DateOnly Date, decimal Close)?> GetHistoricalCloseAsync(int instrumentId, DateOnly date) =>
        priceService.GetCloseOnAsync(instrumentId, date);

    public async Task<TradesIndexViewModel> GetIndexAsync(string filter, string ticker = "")
    {
        var query = db.Trades.Include(t => t.Instrument).AsQueryable();

        query = filter switch
        {
            "open"   => query.Where(t => t.ExitPrice == null),
            "closed" => query.Where(t => t.ExitPrice != null),
            _        => query,
        };

        if (!string.IsNullOrEmpty(ticker))
            query = query.Where(t => t.Instrument.Ticker == ticker);

        var trades = await query.OrderByDescending(t => t.EntryDate).ToListAsync();

        var availableTickers = await db.Trades
            .Include(t => t.Instrument)
            .Select(t => t.Instrument.Ticker)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync();

        return new TradesIndexViewModel
        {
            Trades = trades,
            Filter = filter,
            Ticker = ticker,
            AvailableTickers = availableTickers,
        };
    }

    public async Task<TradeFormViewModel> GetFormViewModelAsync(int? tradeId = null, int? preSelectInstrumentId = null)
    {
        Trade trade;

        if (tradeId is not null)
        {
            trade = await db.Trades.FindAsync(tradeId) ?? new Trade();
        }
        else
        {
            trade = new Trade
            {
                EntryDate = DateTime.Today,
                Direction = TradeDirection.Buy,
                InstrumentId = preSelectInstrumentId ?? 0,
            };
        }

        var instruments = await db.Instruments.OrderBy(i => i.Ticker).ToListAsync();
        int selectedId = tradeId is not null ? trade.InstrumentId : (preSelectInstrumentId ?? 0);

        return new TradeFormViewModel
        {
            Trade = trade,
            Instruments = new SelectList(instruments, nameof(Instrument.Id), nameof(Instrument.Name), selectedId),
        };
    }

    public async Task CreateAsync(Trade model)
    {
        model.CreatedAt = DateTime.UtcNow;
        db.Trades.Add(model);
        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Trade model)
    {
        db.Update(model);
        await db.SaveChangesAsync();
    }

    public async Task<Trade?> DeleteAsync(int id)
    {
        var trade = await db.Trades.FindAsync(id);
        if (trade is null) return null;
        db.Trades.Remove(trade);
        await db.SaveChangesAsync();
        return trade;
    }
}
