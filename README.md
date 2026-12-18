# FinManager

[![CI](https://github.com/Ubaldii/finmanager/actions/workflows/ci.yml/badge.svg)](https://github.com/Ubaldii/finmanager/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

A local web app to track an ETF portfolio and plan a monthly **PAC** (*Piano di Accumulo*, i.e. dollar-cost
averaging). It keeps every purchase, downloads prices and daily history from JustETF, and tells you how to
split the next contribution so the portfolio drifts back to its target weights without ever selling.

I built it for my own investing, and I use it every month. The UI is in Italian.

![Dashboard](docs/screenshots/dashboard.png)

> All figures in the screenshots come from the built-in **demo mode**: the ETFs are real, but prices and
> purchases are generated.

## Features

- **Portfolio**: average cost, current value, and unrealized and realized P&L for each position and in total.
- **PAC calculator**: you set a target weight for each ETF, and the monthly amount goes to the ETFs that are
  under target, in proportion to how far they are from it. You see each ETF's weight before and after the
  contribution, the trend over a chosen period, and the moving average. Then you save all the trades with one
  click.
- **Prices from JustETF** by ISIN, updated on demand. The first update fetches 2 years of daily closes, later
  ones only the missing days. Trades saved without a price get their cost back from that day's close.
- **Single-file Windows exe**: the app opens in its own window (Edge app mode, no address bar), and the server
  stops when you close the window.
- **Responsive layout**, with a collapsible sidebar and a radial menu as a shortcut.

| Portfolio | PAC calculator |
|---|---|
| ![Portfolio](docs/screenshots/portfolio.png) | ![PAC calculator](docs/screenshots/pac-calculator.png) |

| Instrument detail | Mobile |
|---|---|
| ![Instrument](docs/screenshots/instrument.png) | <img src="docs/screenshots/mobile.png" width="260" alt="Mobile" /> |

## Tech stack

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core 10 MVC, C# |
| Data | EF Core 10 + SQLite, code-first migrations applied at startup |
| Frontend | Razor views, Tailwind CSS 3, vanilla JS (no framework) |
| Tests | xUnit, SQLite in-memory and on-disk for data tests |
| CI | GitHub Actions: Tailwind build, `dotnet build`, `dotnet test` |
| Packaging | `dotnet publish` single-file, self-contained `win-x64` exe |

## Architecture

```
View  ──►  Controller  ──►  Service  ──►  EF Core / SQLite
 ▲            │               │
 └── ViewModel┘               └──►  PriceService ──► JustETF API
```

- **Controllers** only handle HTTP and return a strongly-typed ViewModel. They never touch the `DbContext`.
- **Services** (`AddScoped`) hold all the business logic and queries. The pure calculations
  (`PortfolioCalculator`, `PacAllocation`) are static and fully unit-tested.
- **No `ViewBag`**: every view has its own ViewModel.
- **Decimal input** accepts both `113.85` and `113,85` through a custom model binder. Numbers and dates are
  always shown in `it-IT` format, whatever the machine's language.

### How the PAC split works

For each ETF *i* with current value *vᵢ* and target weight *tᵢ*, after a contribution *C* to a portfolio
worth *V*:

```
gapᵢ   = max(0, tᵢ · (V + C) − vᵢ)
shareᵢ = gapᵢ / Σ gap
```

ETFs already above target get nothing, so the portfolio rebalances only through new money. Shares are rounded
to 0.1% and always add up to exactly 100%.

## Getting started

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download) and Node.js 18+ (for Tailwind).

```bash
git clone https://github.com/Ubaldii/finmanager.git
cd finmanager/src/FinancialManagement
npm install && npm run build        # Tailwind CSS (or: npm run watch)

dotnet run -- --FinManager:Demo=true   # demo data, separate database
# or
dotnet run                             # your own data
```

Then open http://localhost:5099.

- **Demo mode** uses its own `financial-demo.db` and fills it on first run with 5 ETFs, 2 years of generated
  prices and a €300/month PAC. Your real database is never opened.
- **Data** lives in `%LOCALAPPDATA%\FinManager` on Windows and `~/.local/share/FinManager` on Linux/macOS. You
  can change the folder with `FinManager:DataFolder` in `appsettings.json`.

- **Backup**: on every start and after every import the app writes a consistent copy of the database
  (`VACUUM INTO`) to a single `financial-backup.db`, overwritten each time, in `OneDrive\FinManager-backup`
  when OneDrive is set up, otherwise in `backup/` next to the data. Change the folder with `FinManager:BackupFolder`.

### Tests

```bash
dotnet test financial-management.slnx
```

### Windows exe

```bash
dotnet publish src/FinancialManagement -p:PublishProfile=Exe   # → publish/FinancialManagement.exe
```

## Notes

- Prices come from JustETF's public endpoints, for personal use. Please be gentle with them: the app fetches at
  most once a day per ETF.
- This is a personal project, not financial advice.

## License

[MIT](LICENSE)
