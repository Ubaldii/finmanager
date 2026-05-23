using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

public class SettingsService(AppDbContext db, IWebHostEnvironment env)
{
    public async Task<SettingsViewModel> GetIndexAsync()
    {
        var apiKey = await db.AppSettings
            .Where(s => s.Key == "TwelveDataApiKey")
            .Select(s => s.Value)
            .FirstOrDefaultAsync() ?? string.Empty;

        var dbPath = Path.Combine(env.ContentRootPath, "financial.db");
        long dbSize = File.Exists(dbPath) ? new FileInfo(dbPath).Length : 0;

        int snapshotCount = await db.PriceSnapshots.CountAsync();
        int oldCount = await db.PriceSnapshots
            .Where(p => p.FetchedAt < DateTime.UtcNow.AddDays(-14))
            .CountAsync();

        return new SettingsViewModel
        {
            ApiKey = apiKey,
            DbSizeKb = dbSize / 1024.0,
            SnapshotCount = snapshotCount,
            OldSnapshotCount = oldCount
        };
    }

    public async Task SaveApiKeyAsync(string key)
    {
        var setting = await db.AppSettings.FindAsync("TwelveDataApiKey");
        if (setting is null)
            db.AppSettings.Add(new AppSetting { Key = "TwelveDataApiKey", Value = key?.Trim() ?? "" });
        else
            setting.Value = key?.Trim() ?? "";

        await db.SaveChangesAsync();
    }

    public async Task<int> CleanOldPricesAsync()
    {
        var cutoff = DateTime.UtcNow.AddDays(-14);
        var old = db.PriceSnapshots.Where(p => p.FetchedAt < cutoff);
        int count = await old.CountAsync();
        db.PriceSnapshots.RemoveRange(old);
        await db.SaveChangesAsync();
        return count;
    }

    public async Task<int> CleanAllPricesAsync()
    {
        int count = await db.PriceSnapshots.CountAsync();
        db.PriceSnapshots.RemoveRange(db.PriceSnapshots);
        await db.SaveChangesAsync();
        return count;
    }
}
