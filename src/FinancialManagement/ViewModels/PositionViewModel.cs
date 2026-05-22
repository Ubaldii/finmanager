using FinancialManagement.Models;

namespace FinancialManagement.ViewModels;

public class PositionViewModel
{
    public Instrument Instrument { get; set; } = null!;
    public decimal PMC { get; set; }
    public decimal OpenQuantity { get; set; }
    public decimal? CurrentPrice { get; set; }
    public decimal CurrentInvested { get; set; }
    public decimal CurrentValue { get; set; }
    public decimal UnrealizedPnl { get; set; }
    public decimal UnrealizedPnlPct { get; set; }
    public decimal RealizedPnl { get; set; }
    public decimal TotalBoughtQty { get; set; }
    public decimal PmcVsCurrentPct => CurrentPrice.HasValue && CurrentPrice > 0
        ? (CurrentPrice.Value - PMC) / PMC * 100
        : 0;
}
