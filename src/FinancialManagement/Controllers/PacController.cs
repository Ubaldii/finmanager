using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class PacController(PacService pacService) : Controller
{
    public async Task<IActionResult> Index()
    {
        return View(await pacService.GetCalculatorAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Proposal(decimal amount)
    {
        return Json(await pacService.GetProposalAsync(amount));
    }

    public async Task<IActionResult> Targets()
    {
        return View(await pacService.GetTargetsAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Targets(SavePacTargetsRequest request)
    {
        await pacService.SaveTargetsAsync(request);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SaveTrades([FromBody] SavePacRequest request)
    {
        var (saved, skipped) = await pacService.SaveTradesAsync(request);
        var noPrice = skipped.Count > 0 ? $" Senza prezzo: {string.Join(", ", skipped)}." : "";
        return saved == 0
            ? Json(new { success = false, message = "Nessun trade da salvare." + noPrice })
            : Json(new { success = true, message = (saved == 1 ? "1 trade salvato." : $"{saved} trade salvati.") + noPrice });
    }
}
