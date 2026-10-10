using FinancialManagement.Data;
using FinancialManagement.ModelBinding;
using FinancialManagement.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
    options.ModelBinderProviders.Insert(0, new DecimalModelBinderProvider()));

var dbPath = Path.Combine(builder.Environment.ContentRootPath, "financial.db");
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

app.Run();
