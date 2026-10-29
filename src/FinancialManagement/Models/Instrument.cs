using System.ComponentModel.DataAnnotations;

namespace FinancialManagement.Models;

public enum InstrumentType { Stock, ETF }

public class Instrument
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string Ticker { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public InstrumentType Type { get; set; }

    [MaxLength(50)]
    public string? Exchange { get; set; }

    [MaxLength(20)]
    public string? ISIN { get; set; }

    public string? Notes { get; set; }

    // Peso obiettivo sul portafoglio ETF, in percentuale: decide come si ripartisce la tranche del PAC. Null finché non viene impostato.
    public decimal? TargetWeight { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Trade> Trades { get; set; } = [];
    public ICollection<PriceSnapshot> PriceSnapshots { get; set; } = [];
    public ICollection<PriceHistory> PriceHistory { get; set; } = [];
}
