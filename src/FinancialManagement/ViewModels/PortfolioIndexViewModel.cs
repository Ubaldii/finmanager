namespace FinancialManagement.ViewModels;

public class PortfolioIndexViewModel
{
    public List<PositionViewModel> Positions { get; init; } = [];
    public DateTime? LastPriceUpdate { get; init; }
}
