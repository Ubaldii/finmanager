using System.Text.Json;
using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PriceService(AppDbContext db)
{
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    public async Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdateAllPricesAsync()
    {
        var instruments = await db.Instruments.ToListAsync();
        if (instruments.Count == 0)
            return (0, 0, "Nessuno strumento da aggiornare.", []);

        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);

        int updated = 0, failed = 0;
        var errors = new List<string>();

        foreach (var instrument in instruments)
        {
            var yahooTicker = ToYahooTicker(instrument.Ticker);
            var url = $"https://query2.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(yahooTicker)}?interval=1d&range=1d";

            try
            {
                var response = await client.GetAsync(url);
                if (!response.IsSuccessStatusCode)
                {
                    errors.Add($"{instrument.Ticker}: HTTP {(int)response.StatusCode}");
                    failed++;
                    continue;
                }

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                decimal price = 0, change = 0, changePct = 0;

                if (root.TryGetProperty("chart", out var chart) &&
                    chart.TryGetProperty("result", out var results) &&
                    results.ValueKind == JsonValueKind.Array &&
                    results.GetArrayLength() > 0 &&
                    results[0].TryGetProperty("meta", out var meta))
                {
                    if (meta.TryGetProperty("regularMarketPrice", out var p)) price = p.GetDecimal();
                    if (meta.TryGetProperty("regularMarketChange", out var c)) change = c.GetDecimal();
                    if (meta.TryGetProperty("regularMarketChangePercent", out var pc)) changePct = pc.GetDecimal();
                }

                if (price > 0)
                {
                    db.PriceSnapshots.Add(new PriceSnapshot
                    {
                        InstrumentId = instrument.Id,
                        Price = price,
                        Change = change,
                        ChangePercent = changePct,
                        FetchedAt = DateTime.UtcNow
                    });
                    updated++;
                }
                else
                {
                    errors.Add($"{instrument.Ticker}: prezzo non disponibile nella risposta");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{instrument.Ticker}: {ex.Message}");
                failed++;
            }
        }

        await db.SaveChangesAsync();
        return (updated, failed, $"Aggiornati {updated} strumenti" + (failed > 0 ? $", {failed} falliti." : "."), errors);
    }

    public Task<(int Used, int Limit, bool Configured)> GetQuotaAsync()
        => Task.FromResult((0, 0, false));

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

    private static string ToYahooTicker(string ticker)
    {
        if (ticker.Contains('/'))
            return ticker.Replace('/', '-');

        var colonIndex = ticker.IndexOf(':');
        if (colonIndex < 0) return ticker;

        var symbol = ticker[..colonIndex];
        var exchange = ticker[(colonIndex + 1)..];

        return exchange switch
        {
            "XETR" => $"{symbol}.DE",
            "XMUN" => $"{symbol}.MU",
            "XAMS" => $"{symbol}.AS",
            "XPAR" => $"{symbol}.PA",
            "XLON" => $"{symbol}.L",
            _ => ticker
        };
    }
}
