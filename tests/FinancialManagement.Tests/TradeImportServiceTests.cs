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
    private const string Header = "\"datetime\",\"date\",\"account_type\",\"category\",\"type\",\"asset_class\",\"name\",\"symbol\",\"shares\",\"price\",\"amount\",\"fee\",\"tax\",\"currency\",\"description\",\"transaction_id\"";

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

    private static string Row(string date, string category, string type, string assetClass, string name, string symbol,
        string shares, string price, string amount, string id) =>
        $"\"{date}T10:00:00Z\",\"{date}\",\"DEFAULT\",\"{category}\",\"{type}\",\"{assetClass}\",\"{name}\",\"{symbol}\",\"{shares}\",\"{price}\",\"{amount}\",\"\",\"\",\"EUR\",\"desc, con virgola\",\"{id}\"";

    private static MemoryStream Csv(params string[] rows) =>
        new(Encoding.UTF8.GetBytes(string.Join("\r\n", [Header, .. rows]) + "\r\n"));

    private static readonly string[] SampleRows =
    [
        Row("2026-11-03", "TRADING", "BUY", "FUND", "iShares Core MSCI World", WorldIsin, "0.5", "110.5", "-55.25", "tx-1"),
        Row("2026-11-04", "TRADING", "SELL", "STOCK", "NVIDIA", "US67066G1040", "-1", "150", "150", "tx-2"),
        Row("2026-11-05", "TRADING", "BUY", "CRYPTO", "Ethereum", "XF000ETH0019", "0.01", "3000", "-30", "tx-3"),
        Row("2026-11-06", "CASH", "CUSTOMER_INBOUND", "", "", "", "", "", "100", "tx-4"),
    ];

    [Fact]
    public void Parse_ReadsOnlyTradingBuysAndSells()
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
        Assert.Equal(ImportRowStatus.Unsupported, rows[2].Status);
    }

    [Fact]
    public async Task Preview_RejectsAFileThatIsNotATradeRepublicExport()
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
            db.Instruments.Add(new Instrument { Ticker = "NVDA", Name = "NVIDIA", ISIN = "US67066G1040", Type = InstrumentType.Stock });
            db.Trades.Add(new Trade { InstrumentId = db.Instruments.Single(i => i.ISIN == WorldIsin).Id, Direction = TradeDirection.Buy, EntryDate = new DateTime(2026, 11, 3), EntryPrice = 100, Quantity = 2 });
            await db.SaveChangesAsync();
        }

        using var db2 = NewContext();
        var vm = await new TradeImportService(db2).PreviewAsync(Csv(
            Row("2026-11-03", "TRADING", "BUY", "FUND", "World", WorldIsin, "0.5", "110", "-55", "tx-a"),
            Row("2026-11-04", "TRADING", "BUY", "FUND", "World", WorldIsin, "0.5", "111", "-55.5", "tx-b"),
            Row("2026-10-01", "TRADING", "BUY", "STOCK", "NVIDIA", "US67066G1040", "1", "150", "-150", "tx-c")), null);

        Assert.Equal(ImportRowStatus.BeforeLastTrade, vm.Rows.Single(r => r.TransactionId == "tx-a").Status);
        Assert.Equal(ImportRowStatus.New, vm.Rows.Single(r => r.TransactionId == "tx-b").Status);
        // NVIDIA non ha trade inseriti a mano: si importa anche se è più vecchio.
        Assert.Equal(ImportRowStatus.New, vm.Rows.Single(r => r.TransactionId == "tx-c").Status);
    }

    [Fact]
    public async Task Import_SavesNewRowsOnceAndIgnoresRepeats()
    {
        List<TradeImportRow> rows;
        using (var db = NewContext())
            rows = (await new TradeImportService(db).PreviewAsync(Csv(SampleRows), null)).Rows;

        using (var db = NewContext())
            Assert.Equal(1, await new TradeImportService(db).ImportAsync(rows));

        // Stesso file una seconda volta: niente doppioni, nemmeno se il form insiste.
        using (var db = NewContext())
        {
            var again = await new TradeImportService(db).PreviewAsync(Csv(SampleRows), null);
            Assert.Equal(ImportRowStatus.Duplicate, again.Rows.Single(r => r.TransactionId == "tx-1").Status);
            Assert.Equal(0, await new TradeImportService(db).ImportAsync(rows));
        }

        using var check = NewContext();
        var trade = await check.Trades.SingleAsync();
        Assert.Equal("TR tx-1", trade.Notes);
        Assert.Equal(0.5m, trade.Quantity);
        Assert.Equal(110.5m, trade.EntryPrice);
        Assert.Equal(new DateTime(2026, 11, 3), trade.EntryDate);
        Assert.Equal(TradeDirection.Buy, trade.Direction);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
