namespace FinancialManagement.ViewModels;

public class PacCalculatorViewModel
{
    public decimal TotalAmount { get; set; }

    // Somma degli obiettivi salvati: se non fa 100 il calcolo li riproporziona.
    public decimal TargetsTotal { get; set; }

    // Nessun obiettivo salvato: valgono i pesi di oggi del portafoglio.
    public bool TargetsFromPortfolio { get; set; }
    public List<PacItemViewModel> Items { get; set; } = [];
}

public class PacItemViewModel
{
    public int InstrumentId { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal? CurrentPrice { get; set; }

    // Valore delle quote aperte al prezzo di oggi: serve al peso sul portafoglio.
    public decimal PositionValue { get; set; }

    // Peso obiettivo in percentuale, come è stato salvato.
    public decimal TargetWeight { get; set; }

    // Lo stesso obiettivo riproporzionato perché la somma faccia 100: è quello usato per scostamento e proposta.
    public decimal EffectiveTarget { get; set; }

    // Peso proposto in percentuale della tranche: 0 per gli ETF già al proprio obiettivo o senza prezzo.
    public decimal ProposedWeight { get; set; }
    public bool Selected => ProposedWeight > 0;
}

public class PacTargetsViewModel
{
    // Nessun obiettivo salvato: i campi partono dai pesi di oggi del portafoglio.
    public bool FromPortfolio { get; set; }
    public List<PacTargetItem> Items { get; set; } = [];
}

public class PacTargetItem
{
    public int InstrumentId { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    // Peso di oggi sul portafoglio ETF; null a portafoglio vuoto.
    public decimal? CurrentWeight { get; set; }
    public decimal? TargetWeight { get; set; }
}

public class SavePacTargetsRequest
{
    public List<PacTargetItem> Items { get; set; } = [];
}

// Peso proposto per un ETF quando cambia l'importo totale in pagina.
public class PacProposalItem
{
    public int InstrumentId { get; set; }
    public decimal ProposedWeight { get; set; }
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
