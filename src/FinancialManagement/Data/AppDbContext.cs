using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Instrument> Instruments => Set<Instrument>();
    public DbSet<Trade> Trades => Set<Trade>();
    public DbSet<PriceSnapshot> PriceSnapshots => Set<PriceSnapshot>();
    public DbSet<PriceHistory> PriceHistory => Set<PriceHistory>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Instrument>()
            .HasIndex(i => i.Ticker)
            .IsUnique();

        modelBuilder.Entity<PriceSnapshot>()
            .HasIndex(p => new { p.InstrumentId, p.FetchedAt });

        modelBuilder.Entity<PriceHistory>()
            .HasIndex(p => new { p.InstrumentId, p.Date })
            .IsUnique();
    }
}
