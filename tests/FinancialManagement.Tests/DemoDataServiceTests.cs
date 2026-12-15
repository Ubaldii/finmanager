using FinancialManagement.Data;
using FinancialManagement.Models;
using FinancialManagement.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Tests;

public sealed class DemoDataServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AppDbContext _db;

    public DemoDataServiceTests()
    {
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.Migrate();
    }

    [Fact]
    public async Task Seed_CreatesEtfsWithHistoryAndPacTrades()
    {
        await new DemoDataService(_db).SeedIfEmptyAsync();

        var instruments = await _db.Instruments.ToListAsync();
        Assert.Equal(5, instruments.Count);
        Assert.All(instruments, i => Assert.Equal(InstrumentType.ETF, i.Type));
        Assert.Equal(100m, instruments.Sum(i => i.TargetWeight));

        Assert.True(await _db.PriceHistory.CountAsync() > 5 * 400);
        Assert.False(await _db.PriceHistory.AnyAsync(p => p.Close <= 0));
        Assert.True(await _db.Trades.AllAsync(t => t.Direction == TradeDirection.Buy && t.Quantity > 0));
    }

    [Fact]
    public async Task Seed_DoesNothingWhenDataExists()
    {
        _db.Instruments.Add(new Instrument { Ticker = "MINE", Name = "Real data", Type = InstrumentType.ETF });
        await _db.SaveChangesAsync();

        await new DemoDataService(_db).SeedIfEmptyAsync();

        Assert.Equal(1, await _db.Instruments.CountAsync());
        Assert.Equal(0, await _db.Trades.CountAsync());
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
