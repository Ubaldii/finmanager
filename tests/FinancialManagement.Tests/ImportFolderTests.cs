using System.Text;
using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Tests;

public sealed class ImportFolderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fm-folder-" + Guid.NewGuid().ToString("N"));
    private readonly string _inbox;
    private readonly string _dbPath;

    public ImportFolderTests()
    {
        _inbox = Path.Combine(_dir, "Downloads");
        Directory.CreateDirectory(_inbox);
        _dbPath = Path.Combine(_dir, "financial.db");
        using var db = NewContext();
        db.Database.Migrate();
        db.Instruments.Add(new Instrument { Ticker = "SWDA", Name = "World", ISIN = "IE00B4L5Y983", Type = InstrumentType.ETF });
        db.SaveChanges();
    }

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_dbPath};Pooling=False").Options);

    private void WriteCsv(string name, string isin = "IE00B4L5Y983") =>
        File.WriteAllText(Path.Combine(_inbox, name), $"date,type,isin,shares,price,transaction_id\n2026-11-03,BUY,{isin},1,100,tx-1\n", Encoding.UTF8);

    [Fact]
    public void Resolve_AcceptsOnlyCsvFilesDirectlyInTheFolder()
    {
        WriteCsv("export.csv");
        File.WriteAllText(Path.Combine(_dir, "outside.csv"), "x");
        var folder = new ImportFolder(_inbox);

        Assert.NotNull(folder.Resolve("export.csv"));
        Assert.Null(folder.Resolve("../outside.csv"));
        Assert.Null(folder.Resolve(Path.Combine(_dir, "outside.csv")));
        Assert.Null(folder.Resolve("missing.csv"));
        Assert.Equal(["export.csv"], folder.ListCsvFiles().Select(f => f.Name));
    }

    [Fact]
    public async Task Confirm_DeletesTheFileOnlyWhenAsked()
    {
        WriteCsv("a.csv");
        WriteCsv("b.csv");
        using var db = NewContext();
        var service = new TradeImportService(db, new ImportFolder(_inbox));

        var preview = await service.PreviewFromFolderAsync("a.csv");
        Assert.True(preview.DeleteAfterImport);
        var result = await service.ConfirmAsync(new TradeImportConfirmRequest
            { Rows = preview.RowsToSave.ToList(), SourceFile = "a.csv", DeleteFile = true });

        Assert.Equal(1, result.Added);
        Assert.Equal("a.csv", result.DeletedFile);
        Assert.False(File.Exists(Path.Combine(_inbox, "a.csv")));

        var kept = await service.ConfirmAsync(new TradeImportConfirmRequest { SourceFile = "b.csv", DeleteFile = false });
        Assert.Null(kept.DeletedFile);
        Assert.True(File.Exists(Path.Combine(_inbox, "b.csv")));
    }

    [Fact]
    public async Task Preview_DoesNotProposeDeletingWhenInstrumentsAreMissing()
    {
        WriteCsv("other.csv", isin: "US0378331005");
        using var db = NewContext();

        var preview = await new TradeImportService(db, new ImportFolder(_inbox)).PreviewFromFolderAsync("other.csv");

        Assert.Equal(ImportRowStatus.UnknownInstrument, Assert.Single(preview.Rows).Status);
        Assert.False(preview.DeleteAfterImport);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
