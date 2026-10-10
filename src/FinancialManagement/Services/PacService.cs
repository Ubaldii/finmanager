using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PacService(AppDbContext db, PriceService priceService)
{
    // Una tranche del PAC: un importo mensile in due versamenti.
    private const decimal TrancheAmount = 200m;

    // Finestra della media mobile in mesi, uguale per tutti gli ETF: si sceglie dalla pagina PAC e resta salvata in AppSettings.
    private const string WindowMonthsKey = "PacWindowMonths";
    private const int DefaultWindowMonths = 6;
    private const int MinWindowMonths = 3;
    private const int MaxWindowMonths = 12;

    // Chiusure minime per mese di finestra perché la media sia significativa (un mese ha circa 21 giorni di borsa).
    private const int MinClosesPerMonth = 15;

    // Periodi della colonna Tendenza: due settimane è la distanza tra una tranche e l'altra.
    private static readonly (string Label, Func<DateOnly, DateOnly> Since)[] TrendPeriods =
    [
        ("2 settimane", today => today.AddDays(-14)),
        ("1 mese", today => today.AddMonths(-1)),
        ("3 mesi", today => today.AddMonths(-3)),
    ];

    // Se l'inizio del periodo era festivo vale l'ultima chiusura precedente, al massimo una settimana prima.
    private const int TrendLookbackDays = 7;

    public async Task<PacCalculatorViewModel> GetCalculatorAsync()
    {
        // Solo ETF: le azioni (es. Nvidia) e le crypto sono gestite fuori da FinManager.
        var etfs = await db.Instruments
            .Where(i => i.Type == InstrumentType.ETF)
            .Include(i => i.Trades)
            .OrderBy(i => i.Ticker)
            .ToListAsync();
        var ids = etfs.Select(i => i.Id).ToList();
        var prices = await priceService.GetLatestPricesAsync(ids);

        var windowMonths = await GetWindowMonthsAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = today.AddMonths(-windowMonths);
        // Lo storico parte prima della finestra quanto basta per il periodo di tendenza più lungo.
        var historyFrom = TrendPeriods.Select(p => p.Since(today).AddDays(-TrendLookbackDays)).Append(from).Min();
        var history = (await db.PriceHistory
                .Where(p => ids.Contains(p.InstrumentId) && p.Date >= historyFrom)
                .OrderBy(p => p.Date)
                .Select(p => new { p.InstrumentId, p.Date, p.Close })
                .ToListAsync())
            .ToLookup(p => p.InstrumentId, p => (p.Date, p.Close));

        var items = etfs.Select(etf =>
        {
            var series = history[etf.Id].ToList();
            var closes = series.Where(p => p.Date >= from).Select(p => p.Close).ToList();
            // Senza un prezzo aggiornato vale l'ultima chiusura dello storico.
            decimal? price = prices[etf.Id]?.Price ?? (closes.Count > 0 ? closes[^1] : null);
            var pos = PortfolioCalculator.Calculate(etf, etf.Trades, price);

            var item = new PacItemViewModel
            {
                InstrumentId = etf.Id,
                Ticker = etf.Ticker,
                Name = etf.Name,
                CurrentPrice = price,
                PMC = pos.PMC,
                PmcVsCurrentPct = price.HasValue && pos.PMC > 0 ? (price.Value - pos.PMC) / pos.PMC * 100 : null,
                PositionValue = pos.CurrentValue,
            };

            if (price is null)
                item.ScoreNote = "Prezzo mancante";
            else if (closes.Count < windowMonths * MinClosesPerMonth)
                item.ScoreNote = "Storico insufficiente";
            else if (PacScoring.Distance(closes, price.Value) is { } score)
                (item.Average, item.Distance) = score;
            else
                item.ScoreNote = "Prezzo sempre uguale";

            // Tendenza: prezzo di oggi contro la chiusura di inizio periodo (o dell'ultimo giorno di borsa precedente).
            item.Trends = TrendPeriods.Select(period =>
            {
                var since = period.Since(today);
                var reference = series.LastOrDefault(p => p.Date <= since && p.Date >= since.AddDays(-TrendLookbackDays));
                return price.HasValue && reference.Close > 0 ? (price.Value - reference.Close) / reference.Close * 100 : (decimal?)null;
            }).ToList();

            return item;
        }).ToList();

        var weights = PacScoring.Weights(items.Select(i => i.Distance).ToList());
        for (var i = 0; i < items.Count; i++)
            items[i].ProposedWeight = weights[i];

        return new PacCalculatorViewModel
        {
            TotalAmount = TrancheAmount,
            WindowMonths = windowMonths,
            WindowOptions = Enumerable.Range(MinWindowMonths, MaxWindowMonths - MinWindowMonths + 1).ToList(),
            TrendPeriods = TrendPeriods.Select(p => p.Label).ToList(),
            // Dal più sotto la media al più sopra; in fondo quelli senza punteggio.
            Items = items.OrderBy(i => i.Distance ?? decimal.MaxValue).ThenBy(i => i.Ticker).ToList(),
        };
    }

    private async Task<int> GetWindowMonthsAsync()
    {
        var setting = await db.AppSettings.FindAsync(WindowMonthsKey);
        return int.TryParse(setting?.Value, out var months) && months is >= MinWindowMonths and <= MaxWindowMonths
            ? months
            : DefaultWindowMonths;
    }

    // Salva la finestra scelta; un valore fuori dall'intervallo viene ignorato.
    public async Task SetWindowMonthsAsync(int months)
    {
        if (months is < MinWindowMonths or > MaxWindowMonths) return;

        var setting = await db.AppSettings.FindAsync(WindowMonthsKey);
        if (setting is null)
            db.AppSettings.Add(new AppSetting { Key = WindowMonthsKey, Value = months.ToString() });
        else
            setting.Value = months.ToString();
        await db.SaveChangesAsync();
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
