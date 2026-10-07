using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class SettingsController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();
}
