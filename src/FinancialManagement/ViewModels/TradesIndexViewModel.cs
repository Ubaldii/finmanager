using FinancialManagement.Models;

namespace FinancialManagement.ViewModels;

public class TradesIndexViewModel
{
    public List<Trade> Trades { get; init; } = [];
    public string Filter { get; init; } = "all";
    public string Ticker { get; init; } = "";
    public List<string> AvailableTickers { get; init; } = [];
}
