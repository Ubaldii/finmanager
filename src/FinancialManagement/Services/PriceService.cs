using System.Text.Json;
using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PriceService(AppDbContext db, IHttpClientFactory httpClientFactory, ILogger<PriceService> logger)
{
    private const string BaseUrl = "https://api.twelvedata.com";

    public async Task<(int updated, int failed, string message, IReadOnlyList<string> errors)> UpdateAllPricesAsync()
    {
        var apiKey = await db.AppSettings
            .Where(s => s.Key == "TwelveDataApiKey")
            .Select(s => s.Value)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(apiKey))
            return (0, 0, "API key non configurata. Vai in Impostazioni.", []);

        var instruments = await db.Instruments.ToListAsync();
        if (instruments.Count == 0)
            return (0, 0, "Nessuno strumento da aggiornare.", []);

        // Batch request: tutti i ticker in una sola chiamata API (1 credito per simbolo)
        var tickerList = string.Join(",", instruments.Select(i => i.Ticker));
        var url = $"{BaseUrl}/quote?symbol={tickerList}&apikey={apiKey}";

        var client = httpClientFactory.CreateClient("TwelveData");
        int updated = 0, failed = 0;
        var errors = new List<string>();

        string json;
        try
        {
            var response = await client.GetAsync(url);
            json = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                return (0, instruments.Count, $"Errore HTTP {(int)response.StatusCode}",
                    instruments.Select(i => $"{i.Ticker}: HTTP {(int)response.StatusCode}").ToList());
        }
        catch (Exception ex)
        {
            return (0, instruments.Count, $"Errore di rete: {ex.Message}",
                instruments.Select(i => $"{i.Ticker}: {ex.Message}").ToList());
        }

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Errore globale (es. rate limit)
        if (root.TryGetProperty("status", out var globalStatus) && globalStatus.GetString() == "error")
        {
            var errMsg = root.TryGetProperty("message", out var gMsg) ? gMsg.GetString() ?? "errore sconosciuto" : "errore sconosciuto";
            logger.LogWarning("TwelveData batch error: {Msg}", errMsg);
            return (0, instruments.Count, $"Errore API: {errMsg}",
                instruments.Select(i => $"{i.Ticker}: {errMsg}").ToList());
        }

        foreach (var instrument in instruments)
        {
            // Risposta singola: root è direttamente il quote. Multipla: root[ticker] è il quote.
            var quoteEl = instruments.Count == 1
                ? root
                : root.TryGetProperty(instrument.Ticker, out var el) ? el : default;

            if (quoteEl.ValueKind == JsonValueKind.Undefined)
            {
                errors.Add($"{instrument.Ticker}: simbolo non trovato nella risposta");
                failed++;
                continue;
            }

            if (quoteEl.TryGetProperty("status", out var qStatus) && qStatus.GetString() == "error")
            {
                var errMsg = quoteEl.TryGetProperty("message", out var qMsg) ? qMsg.GetString() ?? "errore sconosciuto" : "errore sconosciuto";
                logger.LogWarning("TwelveData error for {Ticker}: {Msg}", instrument.Ticker, errMsg);
                errors.Add($"{instrument.Ticker}: {errMsg}");
                failed++;
                continue;
            }

            decimal price = 0, change = 0, changePct = 0;

            if (quoteEl.TryGetProperty("close", out var closeEl) && decimal.TryParse(closeEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var closePrice))
                price = closePrice;
            else if (quoteEl.TryGetProperty("price", out var priceEl) && decimal.TryParse(priceEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var directPrice))
                price = directPrice;

            if (quoteEl.TryGetProperty("change", out var changeEl))
                decimal.TryParse(changeEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out change);

            if (quoteEl.TryGetProperty("percent_change", out var pctEl))
                decimal.TryParse(pctEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out changePct);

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

        await db.SaveChangesAsync();
        return (updated, failed, $"Aggiornati {updated} strumenti" + (failed > 0 ? $", {failed} falliti." : "."), errors);
    }

    public async Task<(int Used, int Limit, bool Configured)> GetQuotaAsync()
    {
        var apiKey = await db.AppSettings
            .Where(s => s.Key == "TwelveDataApiKey")
            .Select(s => s.Value)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(apiKey))
            return (0, 0, false);

        var client = httpClientFactory.CreateClient("TwelveData");
        try
        {
            var response = await client.GetAsync($"{BaseUrl}/api_usage?apikey={apiKey}");
            if (!response.IsSuccessStatusCode) return (0, 800, true);

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            int used = 0, limit = 800;
            if (root.TryGetProperty("current_usage", out var usedEl)) used = usedEl.GetInt32();
            if (root.TryGetProperty("plan_limit", out var limitEl)) limit = limitEl.GetInt32();

            return (used, limit, true);
        }
        catch
        {
            return (0, 800, true);
        }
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
}
