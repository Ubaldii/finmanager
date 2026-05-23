# financial-management — Project Rules

## Architecture

### MVC Flow
```
View → Controller → Service → Controller → View
```
- **Controller**: gestisce solo il flow HTTP (`[HttpGet]` / `[HttpPost]`), delega tutta la logica al service, restituisce la View con un ViewModel tipizzato.
- **Service**: contiene tutta la logica di business, le query al DB (EF Core), le chiamate ad altri service (es. PriceService, PortfolioCalculator). Registrato come `AddScoped<>` in `Program.cs`.
- **View**: riceve un ViewModel fortemente tipizzato via `@model`. Non accede a ViewBag.

### Regole ferme
- **Niente ViewBag.** Ogni dato passato alla view deve essere in un ViewModel o DTO dedicato.
- Ogni feature ha il proprio ViewModel (es. `InstrumentsIndexViewModel`, `InstrumentDetailsViewModel`).
- I controller non toccano `AppDbContext` direttamente — solo i service lo fanno.
