using FinancialManagement.Data;
using FinancialManagement.ModelBinding;
using FinancialManagement.Services;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Net.Sockets;

// Avviato come exe (fuori da dotnet run) i file dell'app stanno accanto all'exe, qualunque sia la cartella di avvio.
var isDevelopment = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = isDevelopment ? null : AppContext.BaseDirectory,
});

// Un DB solo, fuori dal repo: lo usano sia l'exe sia dotnet run.
// Se FinManager:DataFolder è vuoto, i dati stanno nella cartella dati dell'utente (es. %LOCALAPPDATA%\FinManager).
var dataFolder = builder.Configuration["FinManager:DataFolder"];
if (string.IsNullOrWhiteSpace(dataFolder))
    dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinManager");
Directory.CreateDirectory(dataFolder);
// Modalità demo (FinManager:Demo=true): DB separato con dati finti, quello vero non viene mai aperto.
var isDemo = builder.Configuration.GetValue<bool>("FinManager:Demo");
var dbPath = Path.Combine(dataFolder, isDemo ? "financial-demo.db" : "financial.db");

// L'indirizzo è uno solo: se FinManager è già aperto, l'exe apre un'altra finestra invece di avviare un secondo server.
const string DefaultUrl = "http://localhost:5099";
// Senza appsettings.json accanto all'exe (es. exe copiato sul Desktop) si usa comunque la porta di sempre.
if (string.IsNullOrWhiteSpace(builder.Configuration["Urls"]))
    builder.WebHost.UseUrls(DefaultUrl);
var appUrl = new Uri((builder.Configuration["Urls"] is { Length: > 0 } urls ? urls : DefaultUrl).Split(';')[0]);
if (!isDevelopment && IsListening(appUrl))
{
    OpenWindow(appUrl, dataFolder);
    return;
}

builder.Services.AddControllersWithViews(options =>
    options.ModelBinderProviders.Insert(0, new DecimalModelBinderProvider()));

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddHttpClient<PriceService>(c =>
{
    c.DefaultRequestHeaders.UserAgent.ParseAdd(PriceService.UserAgent);
    c.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<InstrumentsService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<PortfolioService>();
builder.Services.AddScoped<TradesService>();
builder.Services.AddScoped<PacService>();
builder.Services.AddScoped<DemoDataService>();
builder.Services.AddScoped<DbBackupService>();
builder.Services.AddSingleton(new ImportFolder(ImportFolder.ResolvePath(builder.Configuration["FinManager:ImportFolder"])));
builder.Services.AddScoped<TradeImportService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // Backup prima di qualunque migrazione, così c'è sempre una copia dello stato precedente.
    if (!isDemo)
    {
        var backupFolder = DbBackupService.ResolveFolder(
            builder.Configuration["FinManager:BackupFolder"], dataFolder, Environment.GetEnvironmentVariable("OneDrive"));
        var keep = builder.Configuration.GetValue("FinManager:BackupKeep", DbBackupService.DefaultKeep);
        await scope.ServiceProvider.GetRequiredService<DbBackupService>().BackupAsync(dbPath, backupFolder, keep);
    }
    db.Database.Migrate();
    if (isDemo)
        await scope.ServiceProvider.GetRequiredService<DemoDataService>().SeedIfEmptyAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

// Numeri e date sempre all'italiana (1.234,56 €), qualunque sia la lingua del PC.
var italian = new System.Globalization.CultureInfo("it-IT");
app.UseRequestLocalization(new Microsoft.AspNetCore.Builder.RequestLocalizationOptions
{
    DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(italian),
    SupportedCultures = [italian],
    SupportedUICultures = [italian],
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

// L'exe non ha console: FinManager si chiude quando si chiude la sua finestra.
if (!isDevelopment)
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var window = OpenWindow(appUrl, dataFolder);
        if (window is null) return;
        window.EnableRaisingEvents = true;
        window.Exited += (_, _) => app.Lifetime.StopApplication();
    });

app.Run();

static bool IsListening(Uri url)
{
    try
    {
        using var client = new TcpClient();
        client.Connect(url.Host, url.Port);
        return true;
    }
    catch (SocketException)
    {
        return false;
    }
}

// FinManager in una finestra sua: Edge in modalità app, senza barra degli indirizzi né schede.
// Il profilo Edge è dedicato, così il processo avviato è quello della finestra e la sua chiusura si vede.
// Senza Edge si apre il browser predefinito e non si restituisce nessun processo da seguire.
static Process? OpenWindow(Uri url, string dataFolder)
{
    var edge = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
    }
    .Select(folder => Path.Combine(folder, "Microsoft", "Edge", "Application", "msedge.exe"))
    .FirstOrDefault(File.Exists);

    if (edge is null)
    {
        Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
        return null;
    }

    var profile = Path.Combine(dataFolder, "edge-app");
    return Process.Start(new ProcessStartInfo(edge)
    {
        ArgumentList = { $"--app={url}", $"--user-data-dir={profile}", "--no-first-run", "--no-default-browser-check", "--window-size=1400,900" },
    });
}
