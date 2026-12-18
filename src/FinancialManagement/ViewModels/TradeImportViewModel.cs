namespace FinancialManagement.ViewModels;

public enum ImportRowStatus { New, Duplicate, BeforeLastTrade, UnknownInstrument, Unsupported }

// Una riga di acquisto/vendita letta dall'export, con l'esito del confronto con i dati dell'app.
public class TradeImportRow
{
    public string TransactionId { get; set; } = "";
    public DateOnly Date { get; set; }
    public bool IsSell { get; set; }
    public string Isin { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Shares { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
    public ImportRowStatus Status { get; set; }
    public string? Ticker { get; set; }
}

public class TradeImportViewModel
{
    public List<TradeImportRow> Rows { get; set; } = [];
    public string? FileName { get; set; }
    public string? Error { get; set; }

    public IEnumerable<TradeImportRow> NewRows => Rows.Where(r => r.Status == ImportRowStatus.New);
    public int CountOf(ImportRowStatus status) => Rows.Count(r => r.Status == status);
}

// Le righe che l'utente conferma dall'anteprima.
public class TradeImportConfirmRequest
{
    public List<TradeImportRow> Rows { get; set; } = [];
}
