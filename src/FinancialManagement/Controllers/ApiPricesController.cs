using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

[Route("api/prices")]
[IgnoreAntiforgeryToken]
public class ApiPricesController(PriceService priceService) : Controller
{
    [HttpGet("quota")]
    public async Task<IActionResult> Quota()
    {
        var (used, limit, configured) = await priceService.GetQuotaAsync();
        if (!configured)
            return Ok(new { configured = false });
        return Ok(new { configured = true, used, limit, remaining = limit - used });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        var (updated, failed, message, errors) = await priceService.UpdateAllPricesAsync();
        return Ok(new { success = failed == 0, updated, failed, message, errors });
    }
}
