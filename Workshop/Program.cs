using Microsoft.EntityFrameworkCore;
using MinistryLab.Components;
using MinistryLab.Data;
using MinistryLab.Services;

var builder = WebApplication.CreateBuilder(args);
// Interactive Server runs component event handlers in ASP.NET Core and sends UI updates to the browser.
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var connectionString = builder.Configuration.GetConnectionString("MinistryLabBudget")
    ?? throw new InvalidOperationException("Connection string 'MinistryLabBudget' is required.");
// Fail before opening a connection if a machine-wide override targets another environment.
var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
if (sql.InitialCatalog != "MinistryLab_Day4_DB" || sql.DataSource != "localhost" || !sql.IntegratedSecurity)
    throw new InvalidOperationException("Day 4 requires its dedicated local database and Windows authentication.");

// Use one EF Core context per operation.
builder.Services.AddDbContextFactory<BudgetDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddSingleton<LedgerChangeNotifier>();
builder.Services.AddScoped<ILedger, EfCoreLedger>();

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
// The browser downloads CSV through a normal HTTP request, independently of the interactive circuit.
app.MapGet("/reports/summary.csv", SummaryExport.Download);
app.MapBudgetApi();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

