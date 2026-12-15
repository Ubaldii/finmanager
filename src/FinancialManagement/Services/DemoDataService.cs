using FinancialManagement.Data;
using FinancialManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace FinancialManagement.Services;

// Dati finti per provare l'app e fare screenshot: ETF reali, ma prezzi e versamenti inventati.
// Si attiva con FinManager:Demo=true e scrive solo in financial-demo.db, mai nel DB vero.
public class DemoDataService(AppDbContext db)
{
    private sealed record DemoEtf(string Ticker, string Name, string Isin, string Exchange,
        decimal TargetWeight, decimal StartPrice, double DailyDrift, double DailyVolatility);

    private static readonly DemoEtf[] Etfs =
    [
        new("VWCE", "Vanguard FTSE All-World UCITS ETF (USD) Accumulating", "IE00BK5BQT80", "XETRA", 50m, 98m, 0.00040, 0.0085),
        new("SXR8", "iShares Core S&P 500 UCITS ETF (Acc)", "IE00B5BMR087", "XETRA", 20m, 440m, 0.00050, 0.0095),
        new("EIMI", "iShares Core MSCI EM IMI UCITS ETF (Acc)", "IE00BKM4GZ66", "Borsa Italiana", 10m, 29m, 0.00015, 0.0100),
        new("MEUD", "Amundi Stoxx Europe 600 UCITS ETF Acc", "LU0908500753", "Borsa Italiana", 10m, 220m, 0.00025, 0.0080),
        new("INRG", "iShares Global Clean Energy UCITS ETF", "IE00B1XNHC34", "Borsa Italiana", 10m, 8.5m, -0.00010, 0.0160),
    ];

    private const decimal MonthlyAmount = 300m;
    private const int HistoryDays = 730;
    private const int PacMonths = 20;

    public async Task SeedIfEmptyAsync()
    {
        if (await db.Instruments.AnyAsync())
            return;

        var random = new Random(42);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstDay = today.AddDays(-HistoryDays);

        foreach (var etf in Etfs)
        {
            var instrument = new Instrument
            {
                Ticker = etf.Ticker,
                Name = etf.Name,
                Type = InstrumentType.ETF,
                Exchange = etf.Exchange,
                ISIN = etf.Isin,
                TargetWeight = etf.TargetWeight,
                CreatedAt = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            };
            db.Instruments.Add(instrument);

            // Passeggiata casuale con deriva: chiusure giornaliere dei soli giorni feriali.
            var closes = new SortedDictionary<DateOnly, decimal>();
            var price = (double)etf.StartPrice;
            for (var day = firstDay; day <= today; day = day.AddDays(1))
            {
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    continue;
                price *= Math.Exp(etf.DailyDrift + etf.DailyVolatility * NextGaussian(random));
                closes[day] = Math.Round((decimal)price, 4);
            }

            foreach (var (date, close) in closes)
                instrument.PriceHistory.Add(new PriceHistory { Date = date, Close = close });

            // Ultime due settimane anche come snapshot: le usano la pagina dello strumento e "Prezzi aggiornati".
            var recent = closes.TakeLast(14).ToList();
            for (var i = 0; i < recent.Count; i++)
            {
                var (date, close) = recent[i];
                var previous = i > 0 ? recent[i - 1].Value : close;
                instrument.PriceSnapshots.Add(new PriceSnapshot
                {
                    Price = close,
                    Change = close - previous,
                    ChangePercent = previous == 0 ? 0 : Math.Round((close - previous) / previous * 100, 4),
                    FetchedAt = date == today
                        ? DateTime.UtcNow
                        : date.ToDateTime(new TimeOnly(17, 45), DateTimeKind.Local).ToUniversalTime(),
                });
            }

            // PAC: due versamenti al mese (il 1° e il 15), ripartiti sui pesi obiettivo.
            for (var month = PacMonths; month >= 0; month--)
            {
                foreach (var dayOfMonth in new[] { 1, 15 })
                {
                    var monthStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-month);
                    var target = monthStart.AddDays(dayOfMonth - 1);
                    var tradeDay = closes.Keys.FirstOrDefault(d => d >= target);
                    if (tradeDay == default || tradeDay > today)
                        continue;

                    var close = closes[tradeDay];
                    var amount = MonthlyAmount / 2 * etf.TargetWeight / 100;
                    instrument.Trades.Add(new Trade
                    {
                        Direction = TradeDirection.Buy,
                        EntryDate = tradeDay.ToDateTime(TimeOnly.MinValue),
                        EntryPrice = close,
                        Quantity = Math.Round(amount / close, 6),
                        CreatedAt = tradeDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    });
                }
            }
        }

        await db.SaveChangesAsync();
    }

    private static double NextGaussian(Random random)
    {
        var u1 = 1.0 - random.NextDouble();
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }
}
