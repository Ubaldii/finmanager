using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinancialManagement.Models;

public enum TradeDirection { Buy, Sell }

public class Trade
{
    public int Id { get; set; }

    public int InstrumentId { get; set; }
    public Instrument Instrument { get; set; } = null!;

    public TradeDirection Direction { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal EntryPrice { get; set; }

    public DateTime EntryDate { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal Quantity { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal? ExitPrice { get; set; }

    public DateTime? ExitDate { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal? StopLoss { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal? TakeProfit { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
