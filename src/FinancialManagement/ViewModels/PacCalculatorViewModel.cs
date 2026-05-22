using FinancialManagement.Models;

namespace FinancialManagement.ViewModels;

public class PacCalculatorViewModel
{
    public decimal TotalAmount { get; set; }
    public List<PacItemViewModel> Items { get; set; } = [];
}

public class PacItemViewModel
{
    public int InstrumentId { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public int Weight { get; set; } = 1;
    public decimal AllocatedAmount { get; set; }
    public decimal? CurrentPrice { get; set; }
    public decimal SharesToBuy => CurrentPrice.HasValue && CurrentPrice > 0
        ? AllocatedAmount / CurrentPrice.Value
        : 0;
    public decimal PMC { get; set; }
    public decimal PmcVsCurrentPct => CurrentPrice.HasValue && CurrentPrice > 0
        ? (CurrentPrice.Value - PMC) / PMC * 100
        : 0;
    public bool Selected { get; set; }
}
