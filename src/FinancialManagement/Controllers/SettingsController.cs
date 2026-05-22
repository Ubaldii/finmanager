using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Controllers;

public class SettingsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var apiKey = await db.AppSettings
            .Where(s => s.Key == "TwelveDataApiKey")
            .Select(s => s.Value)
            .FirstOrDefaultAsync() ?? string.Empty;

        var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "financial.db");
        long dbSize = System.IO.File.Exists(dbPath) ? new FileInfo(dbPath).Length : 0;
        int snapshotCount = await db.PriceSnapshots.CountAsync();
        int oldCount = await db.PriceSnapshots
            .Where(p => p.FetchedAt < DateTime.UtcNow.AddDays(-14))
            .CountAsync();

        ViewBag.ApiKey = apiKey;
        ViewBag.DbSizeKb = dbSize / 1024.0;
        ViewBag.SnapshotCount = snapshotCount;
        ViewBag.OldSnapshotCount = oldCount;

        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveApiKey(string apiKey)
    {
        var setting = await db.AppSettings.FindAsync("TwelveDataApiKey");
        if (setting is null)
            db.AppSettings.Add(new AppSetting { Key = "TwelveDataApiKey", Value = apiKey?.Trim() ?? "" });
        else
            setting.Value = apiKey?.Trim() ?? "";

        await db.SaveChangesAsync();
        TempData["Success"] = "API key salvata.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanOldPrices()
    {
        var cutoff = DateTime.UtcNow.AddDays(-14);
        var old = db.PriceSnapshots.Where(p => p.FetchedAt < cutoff);
        int count = await old.CountAsync();
        db.PriceSnapshots.RemoveRange(old);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Eliminati {count} snapshot precedenti ai 14 giorni.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanAllPrices()
    {
        int count = await db.PriceSnapshots.CountAsync();
        db.PriceSnapshots.RemoveRange(db.PriceSnapshots);
        await db.SaveChangesAsync();
        TempData["Success"] = $"Eliminati {count} snapshot. Storico prezzi svuotato.";
        return RedirectToAction(nameof(Index));
    }
}
