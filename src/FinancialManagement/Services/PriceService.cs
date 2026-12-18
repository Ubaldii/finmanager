using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PriceService(AppDbContext db, HttpClient http)
{
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    // Scraping educato: una richiesta per ETF, distanziate, e niente richieste per chi è già aggiornato oggi.
    private static readonly TimeSpan DelayBetweenRequests = TimeSpan.FromSeconds(1);

    // Anni di storico scaricati al primo giro: lo scoring (FM-5) usa finestre fino a 12 mesi.
    private const int HistoryYears = 2;

    public async Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdateAllPricesAsync()
    {
        // ETF e azioni: JustETF dà quotazioni e storico per entrambi con le stesse API. Le crypto restano fuori.
        var etfs = await db.Instruments.Where(i => i.ISIN != null && i.ISIN != "").ToListAsync();
        if (etfs.Count == 0)
            return (0, 0, "Nessuno strumento da aggiornare.", []);

        var today = DateTime.UtcNow.Date;
        var updatedToday = await db.PriceSnapshots
            .Where(p => p.FetchedAt >= today)
            .Select(p => p.InstrumentId)
            .Distinct()
            .ToListAsync();

        int updated = 0, failed = 0, skipped = 0, historyDays = 0;
        var errors = new List<string>();
        var first = true;

        async Task PoliteDelayAsync()
        {
            if (!first) await Task.Delay(DelayBetweenRequests);
            first = false;
        }

        foreach (var etf in etfs)
        {
            if (string.IsNullOrWhiteSpace(etf.ISIN))
            {
                errors.Add($"{etf.Ticker}: ISIN mancante");
                failed++;
                continue;
            }

            var isin = Uri.EscapeDataString(etf.ISIN.Trim().ToUpperInvariant());

            try
            {
                historyDays += await UpdateHistoryAsync(etf, isin, PoliteDelayAsync);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                // ISIN sconosciuto: lo segnala già la richiesta del prezzo qui sotto.
            }
            catch (Exception ex)
            {
                errors.Add($"{etf.Ticker}: storico non scaricato ({ex.Message})");
            }

            if (updatedToday.Contains(etf.Id))
            {
                skipped++;
                continue;
            }

            await PoliteDelayAsync();
            try
            {
                var quote = await http.GetFromJsonAsync<JustEtfQuote>(
                    $"https://www.justetf.com/api/etfs/{isin}/quote?locale=it&currency=EUR&isin={isin}");

                // ISIN sconosciuto a JustETF: risponde 200 con tutti i campi a null.
                if (quote?.LatestQuote is not { Raw: > 0 } latest)
                {
                    errors.Add($"{etf.Ticker}: prezzo non disponibile su JustETF per {etf.ISIN}");
                    failed++;
                    continue;
                }

                db.PriceSnapshots.Add(new PriceSnapshot
                {
                    InstrumentId = etf.Id,
                    Price = latest.Raw,
                    Change = quote.DtdAmt?.Raw,
                    ChangePercent = quote.DtdPrc?.Raw,
                    FetchedAt = DateTime.UtcNow
                });
                updated++;
            }
            catch (Exception ex)
            {
                errors.Add($"{etf.Ticker}: {ex.Message}");
                failed++;
            }
        }

        await db.SaveChangesAsync();
        var filledTrades = await FillMissingEntryPricesAsync();

        var message = $"Aggiornati {updated} ETF"
            + (skipped > 0 ? $", {skipped} già aggiornati oggi" : "")
            + (failed > 0 ? $", {failed} falliti" : "")
            + (historyDays > 0 ? $", {historyDays} giorni di storico scaricati" : "")
            + (filledTrades > 0 ? $", {filledTrades} prezzi di carico ricostruiti" : "")
            + ".";
        return (updated, failed, message, errors);
    }

    // Scarica la serie storica da JustETF (una richiesta per ETF) e la salva in PriceHistory.
    // Al primo giro prende HistoryYears anni (o dal primo ingresso, se più vecchio); poi solo i giorni mancanti.
    // Restituisce il numero di giorni nuovi salvati.
    private async Task<int> UpdateHistoryAsync(Instrument etf, string isin, Func<Task> politeDelay)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (today.DayOfWeek == DayOfWeek.Saturday) today = today.AddDays(-1);
        if (today.DayOfWeek == DayOfWeek.Sunday) today = today.AddDays(-2);

        var start = today.AddYears(-HistoryYears);
        var firstEntry = await db.Trades
            .Where(t => t.InstrumentId == etf.Id)
            .OrderBy(t => t.EntryDate)
            .Select(t => (DateTime?)t.EntryDate)
            .FirstOrDefaultAsync();
        DateOnly? firstEntryDate = firstEntry is { } fe ? DateOnly.FromDateTime(fe) : null;
        if (firstEntryDate < start)
            start = firstEntryDate.Value;

        var stored = await db.PriceHistory
            .Where(p => p.InstrumentId == etf.Id)
            .GroupBy(p => p.InstrumentId)
            .Select(g => new { Min = g.Min(p => p.Date), Max = g.Max(p => p.Date) })
            .FirstOrDefaultAsync();

        // Il primo giro scarica già da start: se lo storico parte più tardi è perché l'ETF è più giovane.
        // Si riscarica tutto solo se è stato aggiunto un ingresso più vecchio dello storico salvato.
        var coversStart = stored is not null && (firstEntryDate is null || stored.Min <= firstEntryDate.Value.AddDays(7));

        // Già aggiornato a oggi: niente richiesta (un eventuale valore parziale di oggi si corregge al giro dopo).
        if (coversStart && stored!.Max >= today)
            return 0;

        var from = coversStart ? stored!.Max : start;

        await politeDelay();
        var chart = await http.GetFromJsonAsync<JustEtfChart>(
            $"https://www.justetf.com/api/etfs/{isin}/performance-chart?locale=it&currency=EUR"
            + $"&valuesType=MARKET_VALUE&reduceData=false&includeDividends=false"
            + $"&dateFrom={from:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}");

        var existing = await db.PriceHistory
            .Where(p => p.InstrumentId == etf.Id && p.Date >= from)
            .ToDictionaryAsync(p => p.Date);

        var added = 0;
        foreach (var point in chart?.Series ?? [])
        {
            // JustETF riempie sabato e domenica ripetendo il venerdì: non sono giorni di borsa.
            if (point.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            if (point.Value is not { Raw: > 0 } value) continue;

            if (existing.TryGetValue(point.Date, out var row))
            {
                row.Close = value.Raw;
            }
            else
            {
                var newRow = new PriceHistory { InstrumentId = etf.Id, Date = point.Date, Close = value.Raw };
                db.PriceHistory.Add(newRow);
                existing[point.Date] = newRow;
                added++;
            }
        }

        return added;
    }

    // Ingressi senza prezzo di carico (EntryPrice a 0): lo ricostruisce dalla chiusura del giorno dell'ingresso.
    private async Task<int> FillMissingEntryPricesAsync()
    {
        var trades = await db.Trades
            .Where(t => t.EntryPrice <= 0)
            .ToListAsync();

        var filled = 0;
        foreach (var trade in trades)
        {
            var close = await GetCloseOnAsync(trade.InstrumentId, DateOnly.FromDateTime(trade.EntryDate));
            if (close is null) continue;
            trade.EntryPrice = close.Value.Close;
            filled++;
        }

        if (filled > 0) await db.SaveChangesAsync();
        return filled;
    }

    // Chiusura del giorno indicato o, se era festivo, dell'ultimo giorno di borsa precedente (al massimo una settimana prima).
    public async Task<(DateOnly Date, decimal Close)?> GetCloseOnAsync(int instrumentId, DateOnly date)
    {
        // Data mancante o non valida nella richiesta: il binding dà DateOnly.MinValue.
        if (date.Year < 1990) return null;

        var weekBefore = date.AddDays(-7);
        var row = await db.PriceHistory
            .Where(p => p.InstrumentId == instrumentId && p.Date <= date && p.Date >= weekBefore)
            .OrderByDescending(p => p.Date)
            .FirstOrDefaultAsync();
        return row is null ? null : (row.Date, row.Close);
    }

    // Nome, ticker, borsa e tipo di un ETF o di un'azione su JustETF a partire dall'ISIN. Null se JustETF non lo conosce.
    public async Task<InstrumentInfo?> GetInstrumentInfoAsync(string isin)
    {
        var escaped = Uri.EscapeDataString(isin);

        // Profilo ETF: titolo "<nome> | <ticker> | <ISIN>"; con un ISIN che non è un ETF reindirizza alla ricerca.
        var parts = await GetTitlePartsAsync($"https://www.justetf.com/it/etf-profile.html?isin={escaped}", isin);
        var type = InstrumentType.ETF;
        string? ticker = parts is { Length: >= 3 } ? parts[1] : null;
        if (parts is null)
        {
            // Profilo azione: titolo "<nome> azione | quotazione & grafico | <ISIN>", senza ticker.
            await Task.Delay(DelayBetweenRequests);
            parts = await GetTitlePartsAsync($"https://www.justetf.com/it/stock-profiles/{escaped}", isin);
            if (parts is null) return null;
            type = InstrumentType.Stock;
            parts[0] = Regex.Replace(parts[0], @"\s+azione$", "");
            ticker = SuggestTicker(parts[0]);
        }

        await Task.Delay(DelayBetweenRequests);
        var quote = await http.GetFromJsonAsync<JustEtfQuote>(
            $"https://www.justetf.com/api/etfs/{escaped}/quote?locale=it&currency=EUR&isin={escaped}");

        return new InstrumentInfo(parts[0], ticker ?? isin, quote?.QuoteTradingVenue, type);
    }

    private async Task<string[]?> GetTitlePartsAsync(string url, string isin)
    {
        using var response = await http.GetAsync(url);
        if (!response.IsSuccessStatusCode) return null;
        var html = await response.Content.ReadAsStringAsync();
        var title = Regex.Match(html, "<title>(.*?)</title>", RegexOptions.Singleline).Groups[1].Value;
        var parts = WebUtility.HtmlDecode(title).Split(" | ", StringSplitOptions.TrimEntries);
        return parts.Length >= 2 && parts[^1] == isin && parts[0].Length > 0 ? parts : null;
    }

    // JustETF non dà il ticker delle azioni: si propone la prima parola del nome, modificabile dalla scheda.
    public static string SuggestTicker(string name)
    {
        var word = new string(name.TakeWhile(char.IsLetterOrDigit).ToArray());
        return (word.Length > 0 ? word : name)[..Math.Min(8, (word.Length > 0 ? word : name).Length)].ToUpperInvariant();
    }

    public async Task<Dictionary<int, PriceSnapshot?>> GetLatestPricesAsync(IEnumerable<int> instrumentIds)
    {
        var ids = instrumentIds.ToList();
        var snapshots = await db.PriceSnapshots
            .Where(p => ids.Contains(p.InstrumentId))
            .GroupBy(p => p.InstrumentId)
            .Select(g => g.OrderByDescending(p => p.FetchedAt).First())
            .ToListAsync();

        return ids.ToDictionary(id => id, id => snapshots.FirstOrDefault(s => s.InstrumentId == id));
    }

    private sealed record JustEtfQuote(
        [property: JsonPropertyName("latestQuote")] JustEtfValue? LatestQuote,
        [property: JsonPropertyName("dtdAmt")] JustEtfValue? DtdAmt,
        [property: JsonPropertyName("dtdPrc")] JustEtfValue? DtdPrc,
        [property: JsonPropertyName("quoteTradingVenue")] string? QuoteTradingVenue = null);

    public sealed record InstrumentInfo(string Name, string Ticker, string? Exchange, InstrumentType Type = InstrumentType.ETF);

    private sealed record JustEtfValue([property: JsonPropertyName("raw")] decimal Raw);

    private sealed record JustEtfChart(
        [property: JsonPropertyName("series")] List<JustEtfChartPoint>? Series);

    private sealed record JustEtfChartPoint(
        [property: JsonPropertyName("date")] DateOnly Date,
        [property: JsonPropertyName("value")] JustEtfValue? Value);
}
