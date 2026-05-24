using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class InstrumentsService(AppDbContext db, PriceService priceService, IConfiguration config)
{
    public async Task<InstrumentsIndexViewModel> GetIndexAsync()
    {
        var instruments = await db.Instruments
            .Include(i => i.Trades)
            .OrderBy(i => i.Ticker)
            .ToListAsync();

        var prices = await priceService.GetLatestPricesAsync(instruments.Select(i => i.Id));

        var positions = instruments
            .Select(i => PortfolioCalculator.Calculate(i, i.Trades, prices[i.Id]?.Price))
            .ToList();

        return new InstrumentsIndexViewModel
        {
            Positions = positions,
            TradingViewBaseUrl = config["TradingView:BaseUrl"] ?? "https://www.tradingview.com/charts/"
        };
    }

    public async Task<InstrumentDetailsViewModel?> GetDetailsAsync(int id)
    {
        var instrument = await db.Instruments
            .Include(i => i.Trades)
            .Include(i => i.PriceSnapshots)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (instrument is null) return null;

        var prices = await priceService.GetLatestPricesAsync([id]);
        var position = PortfolioCalculator.Calculate(instrument, instrument.Trades, prices[id]?.Price);

        var history = instrument.PriceSnapshots
            .Where(p => p.FetchedAt >= DateTime.UtcNow.AddDays(-14))
            .OrderBy(p => p.FetchedAt)
            .ToList();

        return new InstrumentDetailsViewModel
        {
            Instrument = instrument,
            Position = position,
            History = history
        };
    }

    public async Task<Instrument?> FindAsync(int id) => await db.Instruments.FindAsync(id);

    public async Task CreateAsync(Instrument model)
    {
        model.CreatedAt = DateTime.UtcNow;
        db.Instruments.Add(model);
        await db.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(Instrument model)
    {
        var existing = await db.Instruments.FindAsync(model.Id);
        if (existing is null) return false;

        existing.Ticker = model.Ticker.Trim().ToUpperInvariant();
        existing.Name = model.Name;
        existing.Type = model.Type;
        existing.Currency = model.Currency;
        existing.Exchange = model.Exchange;
        existing.ISIN = model.ISIN;
        existing.TradingViewUrl = model.TradingViewUrl;
        existing.Notes = model.Notes;

        await db.SaveChangesAsync();
        return true;
    }

    public async Task<Instrument?> DeleteAsync(int id)
    {
        var instrument = await db.Instruments
            .Include(i => i.Trades)
            .Include(i => i.PriceSnapshots)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (instrument is null) return null;

        db.Instruments.Remove(instrument);
        await db.SaveChangesAsync();
        return instrument;
    }
}
