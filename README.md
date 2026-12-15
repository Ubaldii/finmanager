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

## Dati

Il database sta in `%LOCALAPPDATA%\FinManager\financial.db` (su Linux/macOS `~/.local/share/FinManager`), fuori dal repo:
lo usano sia `dotnet run` sia l'exe. La cartella si cambia in `appsettings.json` (`FinManager:DataFolder`).
Per un backup copia insieme `financial.db`, `financial.db-wal` e `financial.db-shm`, ad app chiusa.

## Demo

Per provare l'app senza toccare i tuoi dati:

```bash
cd src/FinancialManagement
dotnet run -- --FinManager:Demo=true
```

Usa un database a parte (`financial-demo.db`, nella stessa cartella dei dati) e al primo avvio lo riempie
con 5 ETF reali, 2 anni di prezzi inventati e un PAC finto da 300 € al mese. Il DB vero non viene aperto.
Per ripartire da zero cancella `financial-demo.db`. Se FinManager è già aperto, chiudilo prima: usano la stessa porta.

## Exe

```bash
# Dalla root del repo: crea publish/FinancialManagement.exe (non serve .NET installato)
dotnet publish src/FinancialManagement -p:PublishProfile=Exe
```

Doppio clic sull'exe: FinManager si apre in una finestra sua (Edge in modalità app, senza barra degli
indirizzi né schede) e si chiude quando chiudi la finestra. Se è già aperto, un secondo doppio clic apre
un'altra finestra sullo stesso server. Il profilo Edge dell'app sta nella cartella dei dati, in `edge-app`.
Senza Edge si apre il browser predefinito, e il server resta acceso finché non lo chiudi da Gestione attività.
Prima di ripubblicare chiudi l'exe, altrimenti il file è bloccato.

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
