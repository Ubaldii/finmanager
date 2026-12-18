using System.Globalization;
using System.Text;
using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

// Import dei trade da un file CSV di operazioni, come quelli che esportano broker e banche.
// Le colonne si riconoscono per nome (data, tipo, ISIN, quantità, prezzo; facoltativi importo, commissioni, nome, id),
// il separatore può essere virgola, punto e virgola o tab. Si leggono solo acquisti e vendite.
// Lo strumento si riconosce dall'ISIN e deve già esistere in Strumenti.
// Un trade importato porta in Note "IMP <id>", così un secondo import dello stesso file non lo duplica.
// I trade inseriti a mano (o salvati dal calcolatore PAC) non hanno l'id e spesso hanno quote e prezzi stimati:
// per non duplicarli, le righe fino all'ultimo trade già nell'app per quello strumento si saltano.
public class TradeImportService(AppDbContext db, ImportFolder? folder = null)
{
    public const string NotePrefix = "IMP ";
    private const decimal QuantityTolerance = 0.000001m;

    // Pagina iniziale: i CSV trovati nella cartella di import.
    public TradeImportViewModel Start() => WithFolder(new TradeImportViewModel());

    // Anteprima di un file della cartella di import: dopo la conferma può essere cancellato.
    public async Task<TradeImportViewModel> PreviewFromFolderAsync(string? name)
    {
        var full = folder?.Resolve(name);
        if (full is null)
            return WithFolder(new TradeImportViewModel { Error = "File non trovato nella cartella di import." });

        TradeImportViewModel vm;
        await using (var stream = File.OpenRead(full))
            vm = await PreviewAsync(stream, name);
        vm.SourceFile = name;
        // Se mancano strumenti, il file serve ancora per importare quelle righe dopo averli aggiunti.
        vm.DeleteAfterImport = vm.Error is null && vm.CountOf(ImportRowStatus.UnknownInstrument) == 0;
        return vm;
    }

    // Conferma: salva i trade e, solo se il salvataggio è riuscito e l'utente lo vuole, cancella il file.
    public async Task<TradeImportResult> ConfirmAsync(TradeImportConfirmRequest request)
    {
        var (added, feesUpdated) = await ImportAsync(request.Rows);
        var deleted = request.DeleteFile && request.SourceFile is not null && folder is not null && folder.Delete(request.SourceFile);
        return new TradeImportResult(added, feesUpdated, deleted ? request.SourceFile : null);
    }

    private TradeImportViewModel WithFolder(TradeImportViewModel vm)
    {
        vm.ImportFolder = folder?.Path;
        vm.FolderFiles = folder?.ListCsvFiles() ?? [];
        return vm;
    }

    public async Task<TradeImportViewModel> PreviewAsync(Stream csv, string? fileName)
    {
        List<TradeImportRow> rows;
        try
        {
            rows = Parse(csv);
        }
        catch (FormatException ex)
        {
            return WithFolder(new TradeImportViewModel { FileName = fileName, Error = ex.Message });
        }

        await ClassifyAsync(rows);
        return WithFolder(new TradeImportViewModel
        {
            FileName = fileName,
            Rows = rows.OrderByDescending(r => r.Date).ThenBy(r => r.Isin).ToList(),
        });
    }

    // Salva solo le righe che, ricontrollate adesso, sono ancora nuove: il form dell'anteprima non è fidato.
    public async Task<(int Added, int FeesUpdated)> ImportAsync(IReadOnlyList<TradeImportRow> selected)
    {
        var rows = selected.Select(r => new TradeImportRow
        {
            TransactionId = r.TransactionId, Date = r.Date, IsSell = r.IsSell, Isin = r.Isin,
            Name = r.Name, Shares = Math.Abs(r.Shares), Price = r.Price, Amount = r.Amount, Fee = Math.Abs(r.Fee),
        }).ToList();

        var instruments = await ClassifyAsync(rows);
        var toAdd = rows.Where(r => r.Status == ImportRowStatus.New && r.Shares > 0 && r.Price > 0).ToList();

        foreach (var row in toAdd)
        {
            db.Trades.Add(new Trade
            {
                InstrumentId = instruments[row.Isin].Id,
                Direction = row.IsSell ? TradeDirection.Sell : TradeDirection.Buy,
                EntryDate = row.Date.ToDateTime(TimeOnly.MinValue),
                EntryPrice = row.Price,
                Quantity = row.Shares,
                Fee = row.Fee,
                Notes = NotePrefix + row.TransactionId,
                CreatedAt = DateTime.UtcNow,
            });
        }

        var feeUpdates = rows.Where(r => r.Status == ImportRowStatus.FeeUpdate && r.ExistingTradeId is not null).ToList();
        foreach (var row in feeUpdates)
        {
            var trade = await db.Trades.FindAsync(row.ExistingTradeId);
            if (trade is not null && trade.Fee == 0) trade.Fee = row.Fee;
        }

        await db.SaveChangesAsync();
        return (toAdd.Count, feeUpdates.Count);
    }

    private async Task<Dictionary<string, Instrument>> ClassifyAsync(List<TradeImportRow> rows)
    {
        var instruments = (await db.Instruments.Where(i => i.ISIN != null).ToListAsync())
            .GroupBy(i => i.ISIN!.Trim().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        // Ultimo trade inserito a mano per strumento: uno strumento appena aggiunto importa tutto il suo storico.
        var lastManualByInstrument = (await db.Trades
                .Where(t => t.Notes == null || !t.Notes.StartsWith(NotePrefix))
                .GroupBy(t => t.InstrumentId)
                .Select(g => new { g.Key, Last = g.Max(t => t.EntryDate) })
                .ToListAsync())
            .ToDictionary(x => x.Key, x => DateOnly.FromDateTime(x.Last));
        var minDate = rows.Count > 0 ? rows.Min(r => r.Date).ToDateTime(TimeOnly.MinValue) : DateTime.MinValue;
        var existing = await db.Trades
            .Where(t => t.EntryDate >= minDate)
            .Select(t => new { t.Id, t.InstrumentId, t.EntryDate, t.Quantity, t.Direction, t.Notes, t.Fee })
            .ToListAsync();
        var importedById = existing
            .Where(t => t.Notes != null && t.Notes.StartsWith(NotePrefix))
            .GroupBy(t => t.Notes![NotePrefix.Length..].Trim())
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var row in rows)
        {
            row.Isin = row.Isin.Trim().ToUpperInvariant();
            if (row.Status == ImportRowStatus.Unsupported || !LooksLikeIsin(row.Isin))
            {
                row.Status = ImportRowStatus.Unsupported;
                continue;
            }
            if (!instruments.TryGetValue(row.Isin, out var instrument))
            {
                row.Status = ImportRowStatus.UnknownInstrument;
                continue;
            }

            row.Ticker = instrument.Ticker;
            var direction = row.IsSell ? TradeDirection.Sell : TradeDirection.Buy;
            // Già presente: importato prima (stesso transaction_id) oppure inserito a mano con stessi strumento, giorno e quote.
            var match = importedById.GetValueOrDefault(row.TransactionId)
                ?? existing.FirstOrDefault(t => t.InstrumentId == instrument.Id
                                                && t.Direction == direction
                                                && DateOnly.FromDateTime(t.EntryDate) == row.Date
                                                && Math.Abs(t.Quantity - row.Shares) < QuantityTolerance);
            row.ExistingTradeId = match?.Id;
            // Un trade già presente senza commissioni le riceve dal file: utile per i trade importati prima che si leggessero.
            row.Status = match is not null && match.Fee == 0 && row.Fee > 0 ? ImportRowStatus.FeeUpdate
                : match is not null ? ImportRowStatus.Duplicate
                : lastManualByInstrument.TryGetValue(instrument.Id, out var last) && row.Date <= last ? ImportRowStatus.BeforeLastTrade
                : ImportRowStatus.New;
        }

        return instruments;
    }


    public static List<TradeImportRow> Parse(Stream csv)
    {
        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        var delimiter = DetectDelimiter(text);
        var records = ReadRecords(new StringReader(text), delimiter).ToList();
        if (records.Count == 0)
            throw new FormatException("Il file è vuoto.");

        var header = records[0].Select(NormalizeHeader).ToList();
        int Find(string[] aliases) => aliases.Select(a => header.IndexOf(a)).FirstOrDefault(i => i >= 0, -1);
        var cols = Columns.ToDictionary(c => c.Key, c => Find(c.Value));
        var missing = RequiredFields.Where(f => cols[f] < 0).ToList();
        if (missing.Count > 0)
            throw new FormatException(
                $"Mancano le colonne: {string.Join(", ", missing)}. Il file deve avere almeno data, tipo (acquisto/vendita), ISIN, quantità e prezzo.");

        string Get(List<string> r, string field) => cols[field] is var i and >= 0 && i < r.Count ? r[i].Trim() : "";

        var rows = new List<TradeImportRow>();
        foreach (var (record, index) in records.Skip(1).Select((r, i) => (r, i + 2)))
        {
            // Righe che non sono acquisti o vendite (versamenti, dividendi, carta...) si ignorano.
            bool? isSell = Get(record, "tipo").ToLowerInvariant() switch
            {
                "buy" or "acquisto" or "b" => false,
                "sell" or "vendita" or "s" => true,
                _ => null,
            };
            if (isSell is null) continue;

            try
            {
                var row = new TradeImportRow
                {
                    Date = ParseDate(Get(record, "data")),
                    IsSell = isSell.Value,
                    Isin = Get(record, "isin"),
                    Name = Get(record, "nome"),
                    Shares = Math.Abs(ParseNumber(Get(record, "quantità"))),
                    Price = Math.Abs(ParseNumber(Get(record, "prezzo"))),
                    Amount = Math.Abs(ParseNumber(Get(record, "importo"))),
                    Fee = Math.Abs(ParseNumber(Get(record, "commissioni"))),
                };
                if (row.Amount == 0) row.Amount = Math.Round(row.Shares * row.Price, 2);
                // Senza un id nel file, se ne ricava uno stabile dai dati della riga: serve a non importarla due volte.
                var id = Get(record, "id");
                row.TransactionId = id.Length > 0 ? id : SyntheticId(row);
                rows.Add(row);
            }
            catch (FormatException)
            {
                throw new FormatException($"Riga {index}: data o numeri non leggibili.");
            }
        }
        return rows;
    }

    // Nomi di colonna riconosciuti, già normalizzati (minuscolo, senza spazi né trattini).
    private static readonly Dictionary<string, string[]> Columns = new()
    {
        ["data"] = ["date", "data", "tradedate", "datetime", "dataoperazione"],
        ["tipo"] = ["type", "side", "direction", "action", "tipo", "operazione", "segno"],
        ["isin"] = ["isin", "symbol", "codiceisin"],
        ["quantità"] = ["shares", "quantity", "qty", "units", "quantità", "quantita", "quote"],
        ["prezzo"] = ["price", "unitprice", "prezzo", "prezzounitario"],
        ["importo"] = ["amount", "total", "value", "importo", "controvalore"],
        ["nome"] = ["name", "description", "nome", "descrizione", "titolo"],
        ["commissioni"] = ["fee", "fees", "commission", "commissions", "commissione", "commissioni", "costi"],
        ["id"] = ["transactionid", "orderid", "id", "riferimento"],
    };
    private static readonly string[] RequiredFields = ["data", "tipo", "isin", "quantità", "prezzo"];

    private static string NormalizeHeader(string h) =>
        new(h.Trim().ToLowerInvariant().Where(c => c is not (' ' or '_' or '-' or '.')).ToArray());

    private static char DetectDelimiter(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        return new[] { ',', ';', '\t' }.MaxBy(d => firstLine.Count(c => c == d));
    }

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd.MM.yyyy", "dd-MM-yyyy"];

    private static DateOnly ParseDate(string text)
    {
        // Anche data e ora insieme (2026-11-03T10:00:00Z, 03/11/2026 10:00): conta solo il giorno.
        var day = text.Split(' ', 'T')[0];
        return DateOnly.ParseExact(day, DateFormats, CultureInfo.InvariantCulture);
    }

    // Accetta sia 1234.56 che 1.234,56: l'ultimo tra punto e virgola è il separatore dei decimali.
    private static decimal ParseNumber(string text)
    {
        var t = new string(text.Where(c => char.IsDigit(c) || c is '.' or ',' or '-').ToArray());
        if (t.Length == 0) return 0m;
        var lastDot = t.LastIndexOf('.');
        var lastComma = t.LastIndexOf(',');
        if (lastComma > lastDot) t = t.Replace(".", "").Replace(',', '.');
        else t = t.Replace(",", "");
        return decimal.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static string SyntheticId(TradeImportRow r)
    {
        var key = string.Join('|', r.Date.ToString("yyyy-MM-dd"), r.Isin.ToUpperInvariant(), r.IsSell ? "S" : "B",
            r.Shares.ToString(CultureInfo.InvariantCulture), r.Price.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16].ToLowerInvariant();
    }

    private static bool LooksLikeIsin(string isin) =>
        isin.Length == 12 && char.IsLetter(isin[0]) && char.IsLetter(isin[1]) && isin.All(char.IsLetterOrDigit);

    // CSV con campi tra virgolette (anche con separatori o "" al loro interno).
    private static IEnumerable<List<string>> ReadRecords(TextReader reader, char delimiter)
    {
        var field = new StringBuilder();
        var record = new List<string>();
        var inQuotes = false;
        int c;
        while ((c = reader.Read()) != -1)
        {
            var ch = (char)c;
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { field.Append('"'); reader.Read(); }
                    else inQuotes = false;
                }
                else field.Append(ch);
            }
            else if (ch == '"') inQuotes = true;
            else if (ch == delimiter) { record.Add(field.ToString()); field.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && reader.Peek() == '\n') reader.Read();
                record.Add(field.ToString()); field.Clear();
                if (record.Count > 1 || record[0].Length > 0) yield return record;
                record = [];
            }
            else field.Append(ch);
        }
        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            yield return record;
        }
    }
}
