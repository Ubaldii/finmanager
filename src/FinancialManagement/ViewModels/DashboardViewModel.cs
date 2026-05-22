using FinancialManagement.Models;

namespace FinancialManagement.ViewModels;

public class DashboardViewModel
{
    public decimal TotalInvested { get; set; }
    public decimal TotalCurrentValue { get; set; }
    public decimal TotalUnrealizedPnl { get; set; }
    public decimal TotalUnrealizedPnlPct => TotalInvested > 0
        ? TotalUnrealizedPnl / TotalInvested * 100
        : 0;
    public List<Trade> RecentTrades { get; set; } = [];
    public List<PositionViewModel> Positions { get; set; } = [];
    public DateTime? LastPriceUpdate { get; set; }
}
