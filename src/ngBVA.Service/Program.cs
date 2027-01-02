using Microsoft.EntityFrameworkCore;
using ngBVA.Daten;
using ngBVA.Daten.Dienste;
using ngBVA.Druck;
using ngBVA.Service;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<BvaDbContext>((sp, o) => o.UseNpgsql(
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Ngbva")
    ?? throw new InvalidOperationException("ConnectionStrings:Ngbva fehlt.")));
builder.Services.AddScoped<AuftragDienst>();
builder.Services.AddSingleton(sp => new AuftragEinstellungen(sp.GetRequiredService<IConfiguration>().GetValue("Auftrag:ErsteNummer", 1)));
builder.Services.AddScoped<BuchungDienst>();
builder.Services.AddScoped<DokumentDienst>();
builder.Services.AddSingleton(sp => new DokumentAblage(sp.GetRequiredService<IConfiguration>()["Dokumente:Pfad"]
    ?? throw new InvalidOperationException("Dokumente:Pfad fehlt.")));
builder.Services.AddScoped<DrucklayoutDienst>();
builder.Services.AddScoped<DruckDienst>();
builder.Services.AddScoped<Vorlagen>();
builder.Services.AddHttpClient<GotenbergClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IConfiguration>()["Druck:Url"] ?? throw new InvalidOperationException("Druck:Url fehlt."));
    // Kürzer als die Oberfläche wartet, damit sie die genaue Meldung bekommt.
    http.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<FamilieDienst>();
builder.Services.AddScoped<KundeDienst>();
builder.Services.AddScoped<LebenslaufDienst>();
builder.Services.AddScoped<LeistungDienst>();
builder.Services.AddScoped<MerkmalDienst>();
builder.Services.AddScoped<PruefplanDienst>();
builder.Services.AddScoped<StuecklisteDienst>();
builder.Services.AddScoped<TeileDienst>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<FehlerBehandlung>();
builder.Services.AddOpenApi();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<TeileWerkzeuge>();

var app = builder.Build();

// Genau eine Service-Instanz, deshalb wird das Schema beim Start aktualisiert.
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<BvaDbContext>().Database.MigrateAsync();

app.UseExceptionHandler();
app.MapOpenApi();
app.MapGet("/health", async (BvaDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
app.MapTeileverwaltung();
app.MapMcp("/mcp");

app.Run();
