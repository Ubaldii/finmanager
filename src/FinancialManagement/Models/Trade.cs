using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace FinancialManagement.Models;

public enum TradeDirection { Buy, Sell }

public class Trade
{
    public int Id { get; set; }

    public int InstrumentId { get; set; }
    [ValidateNever]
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
    public decimal? ExitQuantity { get; set; }

    [Column(TypeName = "decimal(18,8)")]
    public decimal? ExitCapital { get; set; }

    // Commissioni pagate per l'operazione (€). Su un acquisto entrano nel costo, su una vendita riducono il ricavo.
    [Column(TypeName = "decimal(18,8)")]
    public decimal Fee { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
