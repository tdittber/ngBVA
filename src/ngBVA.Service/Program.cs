using Microsoft.EntityFrameworkCore;
using ngBVA.Daten;
using ngBVA.Daten.Dienste;
using ngBVA.Service;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<BvaDbContext>((sp, o) => o.UseNpgsql(
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Ngbva")
    ?? throw new InvalidOperationException("ConnectionStrings:Ngbva fehlt.")));
builder.Services.AddScoped<BuchungDienst>();
builder.Services.AddScoped<DokumentDienst>();
builder.Services.AddSingleton(sp => new DokumentAblage(sp.GetRequiredService<IConfiguration>()["Dokumente:Pfad"]
    ?? throw new InvalidOperationException("Dokumente:Pfad fehlt.")));
builder.Services.AddScoped<FamilieDienst>();
builder.Services.AddScoped<MerkmalDienst>();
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
