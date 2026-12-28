using System.Globalization;
using Microsoft.Net.Http.Headers;
using ngBVA.Web;
using ngBVA.Web.Components;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddHttpClient<ServiceClient>((sp, http) =>
{
    http.BaseAddress = new Uri(sp.GetRequiredService<IConfiguration>()["Service:Url"]
        ?? throw new InvalidOperationException("Service:Url fehlt."));
    http.Timeout = TimeSpan.FromSeconds(20);
});

builder.Services.AddScoped<Sitzung>();

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/health", () => Results.Ok());
// Der Browser erreicht den Service nicht direkt, deshalb reicht die Oberfläche Dokumente durch.
app.MapGet("/dokumente/{id:int}", async (int id, ServiceClient client, HttpResponse antwort) =>
{
    try
    {
        var (inhalt, typ, dateiname) = await client.DokumentAsync(id);
        var anzeige = new ContentDispositionHeaderValue("inline");
        anzeige.SetHttpFileName(dateiname);
        antwort.Headers.ContentDisposition = anzeige.ToString();
        antwort.Headers.XContentTypeOptions = "nosniff";
        // Der Inhalt zu einer Id ändert sich nie.
        antwort.Headers.CacheControl = "private, max-age=31536000, immutable";
        return Results.File(inhalt, typ);
    }
    catch (ServiceFehler)
    {
        return Results.NotFound();
    }
});
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
