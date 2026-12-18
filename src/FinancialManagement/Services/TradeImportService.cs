using System.Globalization;
using System.Text;
using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

// Import dei trade dall'export CSV di Trade Republic ("Esportazione operazioni.csv").
// Si leggono solo le righe category=TRADING (BUY/SELL): versamenti, carta, interessi e cashback sono movimenti di cassa.
// Lo strumento si riconosce dall'ISIN (colonna symbol) e deve già esistere in Strumenti.
// Un trade importato porta in Note "TR <transaction_id>", così un secondo import dello stesso file non lo duplica.
// I trade inseriti a mano (o salvati dal calcolatore PAC) non hanno l'id e spesso hanno quote e prezzi stimati:
// per non duplicarli, le righe fino all'ultimo trade già nell'app per quello strumento si saltano.
public class TradeImportService(AppDbContext db)
{
    public const string NotePrefix = "TR ";
    private const decimal QuantityTolerance = 0.000001m;

    private static readonly string[] RequiredColumns = ["date", "category", "type", "asset_class", "name", "symbol", "shares", "price", "amount", "transaction_id"];

    public async Task<TradeImportViewModel> PreviewAsync(Stream csv, string? fileName)
    {
        List<TradeImportRow> rows;
        try
        {
            rows = Parse(csv);
        }
        catch (FormatException ex)
        {
            return new TradeImportViewModel { FileName = fileName, Error = ex.Message };
        }

        await ClassifyAsync(rows);
        return new TradeImportViewModel
        {
            FileName = fileName,
            Rows = rows.OrderByDescending(r => r.Date).ThenBy(r => r.Isin).ToList(),
        };
    }

    // Salva solo le righe che, ricontrollate adesso, sono ancora nuove: il form dell'anteprima non è fidato.
    public async Task<int> ImportAsync(IReadOnlyList<TradeImportRow> selected)
    {
        var rows = selected.Select(r => new TradeImportRow
        {
            TransactionId = r.TransactionId, Date = r.Date, IsSell = r.IsSell, Isin = r.Isin,
            Name = r.Name, Shares = Math.Abs(r.Shares), Price = r.Price, Amount = r.Amount,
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
                Notes = NotePrefix + row.TransactionId,
                CreatedAt = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync();
        return toAdd.Count;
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
            .Select(t => new { t.InstrumentId, t.EntryDate, t.Quantity, t.Direction, t.Notes })
            .ToListAsync();
        var importedIds = existing
            .Where(t => t.Notes != null && t.Notes.StartsWith(NotePrefix))
            .Select(t => t.Notes![NotePrefix.Length..].Trim())
            .ToHashSet();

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
            var duplicate = importedIds.Contains(row.TransactionId)
                || existing.Any(t => t.InstrumentId == instrument.Id
                                     && t.Direction == direction
                                     && DateOnly.FromDateTime(t.EntryDate) == row.Date
                                     && Math.Abs(t.Quantity - row.Shares) < QuantityTolerance);
            row.Status = duplicate ? ImportRowStatus.Duplicate
                : lastManualByInstrument.TryGetValue(instrument.Id, out var last) && row.Date <= last ? ImportRowStatus.BeforeLastTrade
                : ImportRowStatus.New;
        }

        return instruments;
    }


    public static List<TradeImportRow> Parse(Stream csv)
    {
        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var records = ReadRecords(reader).ToList();
        if (records.Count == 0)
            throw new FormatException("Il file è vuoto.");

        var header = records[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var missing = RequiredColumns.Where(c => !header.Contains(c)).ToList();
        if (missing.Count > 0)
            throw new FormatException($"Non sembra un export di Trade Republic: mancano le colonne {string.Join(", ", missing)}.");

        int Col(string name) => header.IndexOf(name);
        string Get(List<string> r, string name) => Col(name) < r.Count ? r[Col(name)].Trim() : "";

        var rows = new List<TradeImportRow>();
        foreach (var record in records.Skip(1))
        {
            if (Get(record, "category") != "TRADING") continue;
            var type = Get(record, "type");
            if (type is not ("BUY" or "SELL")) continue;

            var assetClass = Get(record, "asset_class");
            var row = new TradeImportRow
            {
                TransactionId = Get(record, "transaction_id"),
                Date = DateOnly.ParseExact(Get(record, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                IsSell = type == "SELL",
                Isin = Get(record, "symbol"),
                Name = Get(record, "name"),
                Shares = Math.Abs(ParseDecimal(Get(record, "shares"))),
                Price = ParseDecimal(Get(record, "price")),
                Amount = Math.Abs(ParseDecimal(Get(record, "amount"))),
            };
            if (assetClass == "CRYPTO") row.Status = ImportRowStatus.Unsupported;
            rows.Add(row);
        }
        return rows;
    }

    private static decimal ParseDecimal(string text) =>
        string.IsNullOrEmpty(text) ? 0m : decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static bool LooksLikeIsin(string isin) =>
        isin.Length == 12 && char.IsLetter(isin[0]) && char.IsLetter(isin[1]) && isin.All(char.IsLetterOrDigit);

    // CSV con virgole e campi tra virgolette (anche con virgole o "" al loro interno).
    private static IEnumerable<List<string>> ReadRecords(TextReader reader)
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
            else if (ch == ',') { record.Add(field.ToString()); field.Clear(); }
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
