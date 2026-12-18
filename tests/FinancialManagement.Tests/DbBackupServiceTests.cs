using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinancialManagement.Tests;

public sealed class DbBackupServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fm-backup-" + Guid.NewGuid().ToString("N"));
    private readonly string _dbPath;
    private readonly string _backupDir;

    public DbBackupServiceTests()
    {
        Directory.CreateDirectory(_dir);
        _dbPath = Path.Combine(_dir, "financial.db");
        _backupDir = Path.Combine(_dir, "backup");
    }

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_dbPath};Pooling=False").Options);

    [Fact]
    public async Task Backup_IsAReadableCopyWithTheSameData()
    {
        using (var db = NewContext())
        {
            db.Database.Migrate();
            db.Instruments.Add(new Instrument { Ticker = "TEST", Name = "Test", Type = InstrumentType.ETF });
            await db.SaveChangesAsync();
        }

        string? backup;
        using (var db = NewContext())
            backup = await new DbBackupService(db, NullLogger<DbBackupService>.Instance).BackupAsync(_dbPath, _backupDir);

        Assert.NotNull(backup);
        using var copy = new SqliteConnection($"Data Source={backup};Mode=ReadOnly;Pooling=False");
        copy.Open();
        using var cmd = copy.CreateCommand();
        cmd.CommandText = "select Ticker from Instruments";
        Assert.Equal("TEST", cmd.ExecuteScalar());
    }

    [Fact]
    public async Task Backup_KeepsOnlyTheMostRecent()
    {
        using (var db = NewContext()) db.Database.Migrate();

        using (var db = NewContext())
        {
            var service = new DbBackupService(db, NullLogger<DbBackupService>.Instance);
            for (var i = 0; i < 5; i++)
                await service.BackupAsync(_dbPath, _backupDir, keep: 3, now: new DateTime(2026, 12, 1 + i, 9, 0, 0));
        }

        var files = Directory.GetFiles(_backupDir).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["financial-20261203-090000.db", "financial-20261204-090000.db", "financial-20261205-090000.db"], files);
    }

    [Fact]
    public async Task NoDatabaseYet_NoBackup()
    {
        using var db = NewContext();
        var result = await new DbBackupService(db, NullLogger<DbBackupService>.Instance).BackupAsync(_dbPath, _backupDir);

        Assert.Null(result);
        Assert.False(Directory.Exists(_backupDir));
    }

    [Theory]
    [InlineData("X:\\Mio", "D:\\Dati", "C:\\OneDrive", "X:\\Mio")]
    [InlineData("", "D:\\Dati", "C:\\OneDrive", "C:\\OneDrive/FinManager-backup")]
    [InlineData(null, "D:\\Dati", null, "D:\\Dati/backup")]
    public void ResolveFolder_PrefersConfigThenOneDrive(string? configured, string data, string? oneDrive, string expected)
    {
        Assert.Equal(expected.Replace('/', Path.DirectorySeparatorChar),
            DbBackupService.ResolveFolder(configured, data, oneDrive));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
