using System.ComponentModel.DataAnnotations.Schema;

namespace FinancialManagement.Models;

public class PriceSnapshot
{
    public int Id { get; set; }

    public int InstrumentId { get; set; }
    public Instrument Instrument { get; set; } = null!;

    [Column(TypeName = "decimal(18,8)")]
    public decimal Price { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal? Change { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal? ChangePercent { get; set; }

    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;
}
