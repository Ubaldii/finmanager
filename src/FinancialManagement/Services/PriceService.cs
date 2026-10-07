using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PriceService(AppDbContext db, HttpClient http)
{
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    // Scraping educato: una richiesta per ETF, distanziate, e niente richieste per chi è già aggiornato oggi.
    private static readonly TimeSpan DelayBetweenRequests = TimeSpan.FromSeconds(1);

    public async Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdateAllPricesAsync()
    {
        // Solo ETF: le azioni (es. Nvidia) e le crypto sono gestite fuori da FinManager.
        var etfs = await db.Instruments.Where(i => i.Type == InstrumentType.ETF).ToListAsync();
        if (etfs.Count == 0)
            return (0, 0, "Nessun ETF da aggiornare.", []);

        var today = DateTime.UtcNow.Date;
        var updatedToday = await db.PriceSnapshots
            .Where(p => p.FetchedAt >= today)
            .Select(p => p.InstrumentId)
            .Distinct()
            .ToListAsync();

        int updated = 0, failed = 0, skipped = 0;
        var errors = new List<string>();
        var first = true;

        foreach (var etf in etfs)
        {
            if (string.IsNullOrWhiteSpace(etf.ISIN))
            {
                errors.Add($"{etf.Ticker}: ISIN mancante");
                failed++;
                continue;
            }

            if (updatedToday.Contains(etf.Id))
            {
                skipped++;
                continue;
            }

            if (!first) await Task.Delay(DelayBetweenRequests);
            first = false;

            var isin = Uri.EscapeDataString(etf.ISIN.Trim().ToUpperInvariant());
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

        var message = $"Aggiornati {updated} ETF"
            + (skipped > 0 ? $", {skipped} già aggiornati oggi" : "")
            + (failed > 0 ? $", {failed} falliti." : ".");
        return (updated, failed, message, errors);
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
        [property: JsonPropertyName("dtdPrc")] JustEtfValue? DtdPrc);

    private sealed record JustEtfValue([property: JsonPropertyName("raw")] decimal Raw);
}
