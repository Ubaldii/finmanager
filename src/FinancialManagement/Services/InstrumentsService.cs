using System.Text.RegularExpressions;
using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class InstrumentsService(AppDbContext db, PriceService priceService)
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

        return new InstrumentsIndexViewModel { Positions = positions };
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

    // Crea un ETF dal solo ISIN: nome, ticker e borsa arrivano da JustETF.
    // Restituisce lo strumento creato oppure il motivo per cui non è stato possibile.
    public async Task<(Instrument? Instrument, string? Error)> CreateFromIsinAsync(string? isin)
    {
        isin = isin?.Trim().ToUpperInvariant() ?? "";
        if (!Regex.IsMatch(isin, "^[A-Z]{2}[A-Z0-9]{9}[0-9]$"))
            return (null, "ISIN non valido: servono 12 caratteri, es. IE00B4L5Y983.");

        var existing = await db.Instruments.FirstOrDefaultAsync(i => i.ISIN == isin);
        if (existing is not null)
            return (null, $"{existing.Ticker} è già tra gli strumenti.");

        PriceService.InstrumentInfo? info;
        try
        {
            info = await priceService.GetInstrumentInfoAsync(isin);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return (null, "JustETF non raggiungibile, riprova tra poco.");
        }

        if (info is null)
            return (null, $"JustETF non conosce l'ISIN {isin}.");

        var instrument = new Instrument
        {
            ISIN = isin,
            Name = info.Name,
            Ticker = info.Ticker.ToUpperInvariant(),
            Exchange = info.Exchange,
            Type = InstrumentType.ETF,
            CreatedAt = DateTime.UtcNow,
        };
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync();
        return (instrument, null);
    }

    public async Task<bool> UpdateAsync(Instrument model)
    {
        var existing = await db.Instruments.FindAsync(model.Id);
        if (existing is null) return false;

        existing.Ticker = model.Ticker.Trim().ToUpperInvariant();
        existing.Name = model.Name;
        existing.Exchange = model.Exchange;
        existing.ISIN = model.ISIN;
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
