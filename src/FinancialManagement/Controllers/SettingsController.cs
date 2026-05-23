using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class SettingsController(SettingsService settingsService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await settingsService.GetIndexAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveApiKey(string apiKey)
    {
        await settingsService.SaveApiKeyAsync(apiKey);
        TempData["Success"] = "API key salvata.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanOldPrices()
    {
        int count = await settingsService.CleanOldPricesAsync();
        TempData["Success"] = $"Eliminati {count} snapshot precedenti ai 14 giorni.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanAllPrices()
    {
        int count = await settingsService.CleanAllPricesAsync();
        TempData["Success"] = $"Eliminati {count} snapshot. Storico prezzi svuotato.";
        return RedirectToAction(nameof(Index));
    }
}
