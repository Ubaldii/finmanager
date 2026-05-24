using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class DashboardController(DashboardService dashboardService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var vm = await dashboardService.GetIndexAsync();
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> UpdatePrices()
    {
        var (updated, failed, message, errors) = await dashboardService.UpdatePricesAsync();
        return Json(new { success = failed == 0, message, updated, failed, errors });
    }
}
