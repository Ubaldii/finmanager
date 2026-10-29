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

// L'indirizzo è uno solo: se FinManager è già aperto, l'exe riapre il browser invece di avviarne un secondo.
var appUrl = new Uri(builder.Configuration["Urls"]!.Split(';')[0]);
if (!isDevelopment && IsListening(appUrl))
{
    OpenBrowser(appUrl);
    return;
}

builder.Services.AddControllersWithViews(options =>
    options.ModelBinderProviders.Insert(0, new DecimalModelBinderProvider()));

// Un DB solo, fuori dal repo: lo usano sia l'exe sia dotnet run.
var dataFolder = builder.Configuration["FinManager:DataFolder"]!;
Directory.CreateDirectory(dataFolder);
var dbPath = Path.Combine(dataFolder, "financial.db");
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

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

if (!isDevelopment)
    app.Lifetime.ApplicationStarted.Register(() => OpenBrowser(appUrl));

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

static void OpenBrowser(Uri url) =>
    Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true });
