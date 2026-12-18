namespace FinancialManagement.ViewModels;

public enum ImportRowStatus { New, FeeUpdate, Duplicate, BeforeLastTrade, UnknownInstrument, Unsupported }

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
    public decimal Fee { get; set; }
    public ImportRowStatus Status { get; set; }
    public string? Ticker { get; set; }
    // Trade dell'app che corrisponde alla riga, ricalcolato sul server: mai preso dal form.
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public int? ExistingTradeId { get; set; }
}

public class TradeImportViewModel
{
    public List<TradeImportRow> Rows { get; set; } = [];
    public string? FileName { get; set; }
    public string? Error { get; set; }

    // Righe che la conferma salva: trade nuovi e commissioni da aggiungere a trade già presenti.
    public IEnumerable<TradeImportRow> RowsToSave => Rows.Where(r => r.Status is ImportRowStatus.New or ImportRowStatus.FeeUpdate);
    public int CountOf(ImportRowStatus status) => Rows.Count(r => r.Status == status);
}

// Le righe che l'utente conferma dall'anteprima.
public class TradeImportConfirmRequest
{
    public List<TradeImportRow> Rows { get; set; } = [];
}
