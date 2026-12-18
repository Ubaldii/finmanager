using System.Text;
using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Tests;

public sealed class TradeImportServiceTests : IDisposable
{
    private const string WorldIsin = "IE00B4L5Y983";
    private const string Header = "\"date\",\"type\",\"name\",\"isin\",\"shares\",\"price\",\"amount\",\"currency\",\"note\",\"transaction_id\"";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fm-import-" + Guid.NewGuid().ToString("N"));
    private readonly string _dbPath;

    public TradeImportServiceTests()
    {
        Directory.CreateDirectory(_dir);
        _dbPath = Path.Combine(_dir, "financial.db");
        using var db = NewContext();
        db.Database.Migrate();
        db.Instruments.Add(new Instrument { Ticker = "SWDA", Name = "iShares Core MSCI World", ISIN = WorldIsin, Type = InstrumentType.ETF });
        db.SaveChanges();
    }

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_dbPath};Pooling=False").Options);

    private static string Row(string date, string type, string name, string isin,
        string shares, string price, string amount, string id) =>
        $"\"{date}\",\"{type}\",\"{name}\",\"{isin}\",\"{shares}\",\"{price}\",\"{amount}\",\"EUR\",\"nota, con virgola\",\"{id}\"";

    private static MemoryStream Csv(params string[] rows) =>
        new(Encoding.UTF8.GetBytes(string.Join("\r\n", [Header, .. rows]) + "\r\n"));

    private static readonly string[] SampleRows =
    [
        Row("2026-11-03", "BUY", "iShares Core MSCI World", WorldIsin, "0.5", "110.5", "-55.25", "tx-1"),
        Row("2026-11-04", "SELL", "Apple", "US0378331005", "-1", "150", "150", "tx-2"),
        Row("2026-11-05", "BUY", "Ethereum", "ETH", "0.01", "3000", "-30", "tx-3"),
        Row("2026-11-06", "DEPOSIT", "", "", "", "", "100", "tx-4"),
    ];

    [Fact]
    public void Parse_ReadsOnlyBuysAndSells()
    {
        var rows = TradeImportService.Parse(Csv(SampleRows));

        Assert.Equal(3, rows.Count);
        var world = rows[0];
        Assert.Equal(new DateOnly(2026, 11, 3), world.Date);
        Assert.False(world.IsSell);
        Assert.Equal(0.5m, world.Shares);
        Assert.Equal(110.5m, world.Price);
        Assert.Equal(55.25m, world.Amount);
        Assert.Equal("tx-1", world.TransactionId);

        Assert.True(rows[1].IsSell);
        Assert.Equal(1m, rows[1].Shares);
        Assert.Equal("ETH", rows[2].Isin);
    }

    [Fact]
    public void Parse_ReadsSemicolonFilesWithItalianNumbersAndNoId()
    {
        var csv = "Data;Operazione;Titolo;ISIN;Quantità;Prezzo\r\n" +
                  "03/11/2026;Acquisto;Fondo World;IE00B4L5Y983;1,5;1.234,50\r\n" +
                  "04/11/2026;Dividendo;Fondo World;IE00B4L5Y983;;\r\n";
        var rows = TradeImportService.Parse(new MemoryStream(Encoding.UTF8.GetBytes(csv)));

        var row = Assert.Single(rows);
        Assert.Equal(new DateOnly(2026, 11, 3), row.Date);
        Assert.Equal(1.5m, row.Shares);
        Assert.Equal(1234.50m, row.Price);
        Assert.Equal(1851.75m, row.Amount);
        // Senza colonna id se ne ricava uno stabile, così reimportare lo stesso file non duplica.
        Assert.Equal(row.TransactionId, TradeImportService.Parse(new MemoryStream(Encoding.UTF8.GetBytes(csv)))[0].TransactionId);
        Assert.NotEmpty(row.TransactionId);
    }

    [Fact]
    public async Task Preview_RejectsAFileWithoutTheNeededColumns()
    {
        using var db = NewContext();
        var vm = await new TradeImportService(db).PreviewAsync(new MemoryStream("a,b,c\n1,2,3\n"u8.ToArray()), "x.csv");

        Assert.NotNull(vm.Error);
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task Preview_ClassifiesRows()
    {
        using var db = NewContext();
        var vm = await new TradeImportService(db).PreviewAsync(Csv(SampleRows), "export.csv");

        Assert.Null(vm.Error);
        Assert.Equal(ImportRowStatus.New, vm.Rows.Single(r => r.TransactionId == "tx-1").Status);
        Assert.Equal("SWDA", vm.Rows.Single(r => r.TransactionId == "tx-1").Ticker);
        Assert.Equal(ImportRowStatus.UnknownInstrument, vm.Rows.Single(r => r.TransactionId == "tx-2").Status);
        Assert.Equal(ImportRowStatus.Unsupported, vm.Rows.Single(r => r.TransactionId == "tx-3").Status);
    }

    [Fact]
    public async Task Preview_SkipsRowsUpToTheLastManualTradeOfTheSameInstrument()
    {
        using (var db = NewContext())
        {
            db.Instruments.Add(new Instrument { Ticker = "AAPL", Name = "Apple", ISIN = "US0378331005", Type = InstrumentType.Stock });
            db.Trades.Add(new Trade { InstrumentId = db.Instruments.Single(i => i.ISIN == WorldIsin).Id, Direction = TradeDirection.Buy, EntryDate = new DateTime(2026, 11, 3), EntryPrice = 100, Quantity = 2 });
            await db.SaveChangesAsync();
        }

        using var db2 = NewContext();
        var vm = await new TradeImportService(db2).PreviewAsync(Csv(
            Row("2026-11-03", "BUY", "World", WorldIsin, "0.5", "110", "-55", "tx-a"),
            Row("2026-11-04", "BUY", "World", WorldIsin, "0.5", "111", "-55.5", "tx-b"),
            Row("2026-10-01", "BUY", "Apple", "US0378331005", "1", "150", "-150", "tx-c")), null);

        Assert.Equal(ImportRowStatus.BeforeLastTrade, vm.Rows.Single(r => r.TransactionId == "tx-a").Status);
        Assert.Equal(ImportRowStatus.New, vm.Rows.Single(r => r.TransactionId == "tx-b").Status);
        // Apple non ha trade inseriti a mano: si importa anche se è più vecchio.
        Assert.Equal(ImportRowStatus.New, vm.Rows.Single(r => r.TransactionId == "tx-c").Status);
    }

    [Fact]
    public async Task Import_SavesNewRowsOnceAndIgnoresRepeats()
    {
        List<TradeImportRow> rows;
        using (var db = NewContext())
            rows = (await new TradeImportService(db).PreviewAsync(Csv(SampleRows), null)).Rows;

        using (var db = NewContext())
            Assert.Equal((1, 0), await new TradeImportService(db).ImportAsync(rows));

        // Stesso file una seconda volta: niente doppioni, nemmeno se il form insiste.
        using (var db = NewContext())
        {
            var again = await new TradeImportService(db).PreviewAsync(Csv(SampleRows), null);
            Assert.Equal(ImportRowStatus.Duplicate, again.Rows.Single(r => r.TransactionId == "tx-1").Status);
            Assert.Equal((0, 0), await new TradeImportService(db).ImportAsync(rows));
        }

        using var check = NewContext();
        var trade = await check.Trades.SingleAsync();
        Assert.Equal("IMP tx-1", trade.Notes);
        Assert.Equal(0.5m, trade.Quantity);
        Assert.Equal(110.5m, trade.EntryPrice);
        Assert.Equal(new DateTime(2026, 11, 3), trade.EntryDate);
        Assert.Equal(TradeDirection.Buy, trade.Direction);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public async Task Fees_AreSavedOnNewTradesAndAddedToTradesThatHadNone()
    {
        const string header = "date,type,isin,shares,price,fee,transaction_id\n";
        var withoutFee = header + $"2026-11-03,BUY,{WorldIsin},1,100,,tx-1\n";
        var withFee = header + $"2026-11-03,BUY,{WorldIsin},1,100,1,tx-1\n" + $"2026-11-04,BUY,{WorldIsin},2,100,1.5,tx-2\n";

        // Prima import senza commissioni (come i trade importati prima di questa funzione).
        using (var db = NewContext())
        {
            var service = new TradeImportService(db);
            await service.ImportAsync((await service.PreviewAsync(new MemoryStream(Encoding.UTF8.GetBytes(withoutFee)), null)).Rows);
        }

        using (var db = NewContext())
        {
            var service = new TradeImportService(db);
            var preview = await service.PreviewAsync(new MemoryStream(Encoding.UTF8.GetBytes(withFee)), null);
            Assert.Equal(ImportRowStatus.FeeUpdate, preview.Rows.Single(r => r.TransactionId == "tx-1").Status);
            Assert.Equal(ImportRowStatus.New, preview.Rows.Single(r => r.TransactionId == "tx-2").Status);
            Assert.Equal((1, 1), await service.ImportAsync(preview.RowsToSave.ToList()));
        }

        using var check = NewContext();
        var fees = await check.Trades.OrderBy(t => t.EntryDate).Select(t => t.Fee).ToListAsync();
        Assert.Equal([1m, 1.5m], fees);

        // Una terza volta non cambia più niente.
        var again = await new TradeImportService(check).PreviewAsync(new MemoryStream(Encoding.UTF8.GetBytes(withFee)), null);
        Assert.All(again.Rows, r => Assert.Equal(ImportRowStatus.Duplicate, r.Status));
    }

    [Fact]
    public async Task Import_RefreshesTheBackupWhenSomethingChanged()
    {
        var backupDir = Path.Combine(_dir, "backup");
        using var db = NewContext();
        var backup = new DbBackupService(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<DbBackupService>.Instance,
            new BackupTarget(_dbPath, backupDir));
        var service = new TradeImportService(db, backup);

        var preview = await service.PreviewAsync(Csv(SampleRows), null);
        Assert.Equal((0, 0), await service.ImportAsync([]));
        Assert.False(File.Exists(Path.Combine(backupDir, DbBackupService.FileName)));

        await service.ImportAsync(preview.RowsToSave.ToList());
        Assert.True(File.Exists(Path.Combine(backupDir, DbBackupService.FileName)));
    }
}
