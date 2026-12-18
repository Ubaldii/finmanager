using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PacService(AppDbContext db, PriceService priceService)
{
    // Una tranche del PAC: un importo mensile in due versamenti. È l'importo con cui parte la pagina.
    private const decimal TrancheAmount = 200m;

    private sealed record EtfPosition(Instrument Etf, decimal? Price, decimal Value);

    // Proposta ricalcolata per l'importo scritto in pagina: i pesi dipendono da quanto si versa.
    public async Task<List<PacProposalItem>> GetProposalAsync(decimal amount)
    {
        var calculator = await GetCalculatorAsync(Math.Max(0m, amount));
        return calculator.Items
            .Select(i => new PacProposalItem { InstrumentId = i.InstrumentId, ProposedWeight = i.ProposedWeight })
            .ToList();
    }

    public async Task<PacCalculatorViewModel> GetCalculatorAsync(decimal amount = TrancheAmount)
    {
        var positions = await GetPositionsAsync();
        var portfolio = positions.Sum(p => p.Value);
        var fromPortfolio = positions.All(p => p.Etf.TargetWeight is null);

        // Senza obiettivi salvati valgono i pesi di oggi: la proposta ricalca il portafoglio.
        var targets = positions
            .Select(p => fromPortfolio ? (portfolio > 0 ? p.Value / portfolio * 100 : 0m) : p.Etf.TargetWeight ?? 0m)
            .ToList();
        var targetsTotal = targets.Sum();

        var items = positions.Select((p, i) => new PacItemViewModel
        {
            InstrumentId = p.Etf.Id,
            Ticker = p.Etf.Ticker,
            Name = p.Etf.Name,
            CurrentPrice = p.Price,
            PositionValue = p.Value,
            TargetWeight = targets[i],
            EffectiveTarget = targetsTotal > 0 ? targets[i] / targetsTotal * 100 : 0m,
        }).ToList();

        // Senza prezzo non si possono calcolare le quote: l'ETF resta fuori dalla proposta.
        var weights = PacAllocation.Weights(
            items.Select(i => i.PositionValue).ToList(),
            items.Select(i => i.CurrentPrice > 0 ? i.EffectiveTarget / 100 : 0m).ToList(),
            amount);
        for (var i = 0; i < items.Count; i++)
            items[i].ProposedWeight = weights[i];

        return new PacCalculatorViewModel
        {
            TotalAmount = amount,
            TargetsTotal = targetsTotal,
            TargetsFromPortfolio = fromPortfolio,
            // Dal più sotto il proprio obiettivo al più sopra.
            Items = items
                .OrderBy(i => (portfolio > 0 ? i.PositionValue / portfolio * 100 : 0m) - i.EffectiveTarget)
                .ThenBy(i => i.Ticker)
                .ToList(),
        };
    }

    public async Task<PacTargetsViewModel> GetTargetsAsync()
    {
        var positions = await GetPositionsAsync();
        var portfolio = positions.Sum(p => p.Value);
        var fromPortfolio = positions.All(p => p.Etf.TargetWeight is null);

        return new PacTargetsViewModel
        {
            FromPortfolio = fromPortfolio,
            Items = positions.Select(p =>
            {
                decimal? current = portfolio > 0 ? p.Value / portfolio * 100 : null;
                return new PacTargetItem
                {
                    InstrumentId = p.Etf.Id,
                    Ticker = p.Etf.Ticker,
                    Name = p.Etf.Name,
                    CurrentWeight = current,
                    TargetWeight = fromPortfolio ? Math.Round(current ?? 0m, 1) : p.Etf.TargetWeight ?? 0m,
                };
            }).ToList(),
        };
    }

    // Salva l'obiettivo di tutti gli ETF: un campo vuoto vale 0, i valori fuori da 0-100 vengono riportati nell'intervallo.
    public async Task SaveTargetsAsync(SavePacTargetsRequest request)
    {
        var requested = (request.Items ?? [])
            .GroupBy(t => t.InstrumentId)
            .ToDictionary(g => g.Key, g => g.Last().TargetWeight ?? 0m);

        var etfs = await db.Instruments.Where(i => i.Type == InstrumentType.ETF).ToListAsync();
        foreach (var etf in etfs)
            etf.TargetWeight = Math.Round(Math.Clamp(requested.GetValueOrDefault(etf.Id), 0m, 100m), 2);

        await db.SaveChangesAsync();
    }

    // Solo ETF: le azioni singole non fanno parte del PAC e non hanno un peso obiettivo.
    private async Task<List<EtfPosition>> GetPositionsAsync()
    {
        var etfs = await db.Instruments
            .Where(i => i.Type == InstrumentType.ETF)
            .Include(i => i.Trades)
            .OrderBy(i => i.Ticker)
            .ToListAsync();
        var prices = await priceService.GetLatestPricesAsync(etfs.Select(i => i.Id));
        var today = DateOnly.FromDateTime(DateTime.Today);

        var positions = new List<EtfPosition>();
        foreach (var etf in etfs)
        {
            // Senza un prezzo aggiornato vale l'ultima chiusura dello storico.
            var price = prices[etf.Id]?.Price ?? (await priceService.GetCloseOnAsync(etf.Id, today))?.Close;
            positions.Add(new EtfPosition(etf, price, PortfolioCalculator.Calculate(etf, etf.Trades, price).CurrentValue));
        }
        return positions;
    }

    // Salva gli ingressi confermati con la data di oggi. Il prezzo di carico lo decide il server:
    // l'ultimo prezzo scaricato, lo stesso mostrato nella proposta.
    // Restituisce quanti ne ha salvati e i ticker saltati perché senza prezzo.
    public async Task<(int Saved, IReadOnlyList<string> Skipped)> SaveTradesAsync(SavePacRequest request)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var requested = (request.Trades ?? [])
            .Where(t => t.InstrumentId > 0 && t.Amount > 0)
            .ToList();

        var requestedIds = requested.Select(t => t.InstrumentId).ToList();
        var etfs = await db.Instruments
            .Where(i => i.Type == InstrumentType.ETF && requestedIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Ticker);
        var latest = await priceService.GetLatestPricesAsync(etfs.Keys);

        var saved = 0;
        var skipped = new List<string>();
        foreach (var t in requested.Where(t => etfs.ContainsKey(t.InstrumentId)))
        {
            // Come nella proposta: senza un prezzo aggiornato vale l'ultima chiusura dello storico.
            var price = latest.GetValueOrDefault(t.InstrumentId)?.Price
                ?? (await priceService.GetCloseOnAsync(t.InstrumentId, today))?.Close;
            if (price is not > 0)
            {
                skipped.Add(etfs[t.InstrumentId]);
                continue;
            }

            db.Trades.Add(new Trade
            {
                InstrumentId = t.InstrumentId,
                Direction = TradeDirection.Buy,
                EntryPrice = price.Value,
                Quantity = Math.Round(t.Amount / price.Value, 8),
                EntryDate = DateTime.Today,
                CreatedAt = DateTime.UtcNow,
                Notes = "PAC",
            });
            saved++;
        }

        if (saved > 0) await db.SaveChangesAsync();
        return (saved, skipped);
    }
}
