# FinManager

App web locale per la gestione finanziaria personale di ETF e Azioni.

## Stack

- **Backend:** ASP.NET Core 10 MVC + EF Core + SQLite
- **Frontend:** Razor Views + Tailwind CSS v3

## Setup

```bash
# 1. Installa dotnet-ef (una volta sola)
dotnet tool install --global dotnet-ef

# 2. Entra nel progetto web
cd src/FinancialManagement

# 3. Restore NuGet
dotnet restore

# 4. Installa dipendenze Tailwind
npm install

# 5. Build CSS (terminale separato per watch mode)
npm run watch          # oppure: npm run build

# 6. Avvia l'app
dotnet run

# → http://localhost:5099
```

## Comandi utili

```bash
# Build CSS una volta sola
npm run build

# Migrazione database (se modifichi i modelli)
dotnet ef migrations add <NomeMigrazione>
dotnet ef database update
```

## Navigazione

Il menu è una **ruota radiale** in basso al centro — click per aprire, click su uno spicchio per navigare.

## Prezzi

I prezzi si aggiornano **solo manualmente** (Dashboard → "Aggiorna prezzi").
Arrivano da [JustETF](https://www.justetf.com) per ISIN, in EUR: vengono aggiornati solo gli strumenti
di tipo ETF con l'ISIN compilato, al massimo una volta al giorno per ETF.

Lo stesso pulsante scarica anche la **serie storica** delle chiusure giornaliere (tabella `PriceHistory`):
al primo giro 2 anni (o dalla data del primo ingresso, se più vecchia), poi solo i giorni mancanti.
Con lo storico:

- gli ingressi salvati con prezzo 0 ricevono il prezzo di carico ricostruito dalla chiusura del giorno;
- nel form del trade, scegliendo strumento e data, il prezzo d'acquisto si compila da solo con la
  chiusura di quel giorno (se lo scrivi a mano, non viene toccato).
