namespace FinancialManagement.ViewModels;

public class InstrumentsIndexViewModel
{
    public List<PositionViewModel> Positions { get; init; } = [];
    public string TradingViewBaseUrl { get; init; } = "https://www.tradingview.com/chart/";
}
