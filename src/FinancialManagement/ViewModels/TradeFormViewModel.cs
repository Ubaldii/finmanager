using FinancialManagement.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace FinancialManagement.ViewModels;

public class TradeFormViewModel
{
    public Trade Trade { get; set; } = new();
    public SelectList Instruments { get; set; } = new SelectList(Enumerable.Empty<object>());
}
