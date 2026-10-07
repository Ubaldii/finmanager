using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

[Route("api/prices")]
[IgnoreAntiforgeryToken]
public class ApiPricesController(PriceService priceService) : Controller
{
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        var (updated, failed, message, errors) = await priceService.UpdateAllPricesAsync();
        return Ok(new { success = failed == 0, updated, failed, message, errors });
    }
}
