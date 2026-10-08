using System.ComponentModel.DataAnnotations.Schema;

namespace FinancialManagement.Models;

// Chiusura giornaliera di un ETF, dalla serie storica di JustETF (solo giorni feriali).
public class PriceHistory
{
    public int Id { get; set; }

    public int InstrumentId { get; set; }
    public Instrument Instrument { get; set; } = null!;

    public DateOnly Date { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal Close { get; set; }
}
