namespace FinancialManagement.ViewModels;

public class PacCalculatorViewModel
{
    public decimal TotalAmount { get; set; }
    public int WindowMonths { get; set; }
    public List<int> WindowOptions { get; set; } = [];

    // Periodi selezionabili nella colonna Tendenza, nello stesso ordine di PacItemViewModel.Trends.
    public List<string> TrendPeriods { get; set; } = [];
    public List<PacItemViewModel> Items { get; set; } = [];
}

public class PacItemViewModel
{
    public int InstrumentId { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal? CurrentPrice { get; set; }
    public decimal PMC { get; set; }
    public decimal? PmcVsCurrentPct { get; set; }

    // Variazione % del prezzo di oggi rispetto all'inizio di ogni periodo di tendenza; null senza storico a quella data.
    public List<decimal?> Trends { get; set; } = [];

    // Valore delle quote aperte al prezzo di oggi: serve al peso sul portafoglio.
    public decimal PositionValue { get; set; }

    // Media mobile sulla finestra e distanza del prezzo dalla media in deviazioni standard (negativa = sotto la media).
    public decimal? Average { get; set; }
    public decimal? Distance { get; set; }

    // Null quando lo scoring è calcolabile, altrimenti il motivo (es. storico insufficiente).
    public string? ScoreNote { get; set; }

    // Peso proposto in percentuale: 0 per gli ETF sopra la media o senza punteggio.
    public decimal ProposedWeight { get; set; }
    public bool Selected => ProposedWeight > 0;
}

public class SavePacRequest
{
    public List<PacTradeItem> Trades { get; set; } = [];
}

// Prezzo e quote non arrivano dalla pagina: li calcola il server dal prezzo di oggi.
public class PacTradeItem
{
    public int InstrumentId { get; set; }
    public decimal Amount { get; set; }
}
