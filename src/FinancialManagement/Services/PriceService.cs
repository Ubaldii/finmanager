using System.Text.Json;
using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class PriceService(AppDbContext db, IHttpClientFactory httpClientFactory, ILogger<PriceService> logger)
{
    private const string BaseUrl = "https://api.twelvedata.com";

    public async Task<(int updated, int failed, string message)> UpdateAllPricesAsync()
    {
        var apiKey = await db.AppSettings
            .Where(s => s.Key == "TwelveDataApiKey")
            .Select(s => s.Value)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(apiKey))
            return (0, 0, "API key non configurata. Vai in Impostazioni.");

        var instruments = await db.Instruments.ToListAsync();
        if (instruments.Count == 0)
            return (0, 0, "Nessuno strumento da aggiornare.");

        var client = httpClientFactory.CreateClient("TwelveData");
        int updated = 0, failed = 0;

        foreach (var instrument in instruments)
        {
            try
            {
                var url = $"{BaseUrl}/quote?symbol={Uri.EscapeDataString(instrument.Ticker)}&apikey={apiKey}";
                var response = await client.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    failed++;
                    continue;
                }

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("status", out var status) && status.GetString() == "error")
                {
                    logger.LogWarning("Twelve Data error for {Ticker}: {Msg}", instrument.Ticker,
                        root.TryGetProperty("message", out var msg) ? msg.GetString() : "unknown");
                    failed++;
                    continue;
                }

                decimal price = 0, change = 0, changePct = 0;

                if (root.TryGetProperty("close", out var closeEl) && decimal.TryParse(closeEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var closePrice))
                    price = closePrice;
                else if (root.TryGetProperty("price", out var priceEl) && decimal.TryParse(priceEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var directPrice))
                    price = directPrice;

                if (root.TryGetProperty("change", out var changeEl))
                    decimal.TryParse(changeEl.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out change);

                if (root.TryGetProperty("percent_change", out var pctEl))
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
                    failed++;
                }

                await Task.Delay(250);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to fetch price for {Ticker}", instrument.Ticker);
                failed++;
            }
        }

        await db.SaveChangesAsync();
        return (updated, failed, $"Aggiornati {updated} strumenti" + (failed > 0 ? $", {failed} falliti." : "."));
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
