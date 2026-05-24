using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class PortfolioController(PortfolioService portfolioService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await portfolioService.GetIndexAsync();
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> UpdatePrices()
    {
        var (updated, failed, message, errors) = await portfolioService.UpdatePricesAsync();
        return Json(new { success = failed == 0, message, updated, failed, errors });
    }
}
