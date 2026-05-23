using FinancialManagement.Models;

namespace FinancialManagement.ViewModels;

public class InstrumentDetailsViewModel
{
    public required Instrument Instrument { get; init; }
    public required PositionViewModel Position { get; init; }
    public List<PriceSnapshot> History { get; init; } = [];
}
