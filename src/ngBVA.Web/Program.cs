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
        var (inhalt, typ, dateiname) = await client.DateiAsync($"api/dokumente/{id}");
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
app.MapGet("/druck/stuecklisten/{id:int}", (int id, ServiceClient client, HttpResponse antwort) => DruckAsync($"api/druck/stuecklisten/{id}", client, antwort));
app.MapGet("/druck/preisliste", (int? kategorieId, ServiceClient client, HttpResponse antwort) => 
    DruckAsync($"api/druck/preisliste{(kategorieId is null ? null : $"?kategorieId={kategorieId}")}", client, antwort));
app.MapGet("/druck/drucklayouts/{id:int}", (int id, ServiceClient client, HttpResponse antwort) => DruckAsync($"api/druck/drucklayouts/{id}", client, antwort));
app.MapGet("/druck/codes", (int? auftragId, int[] ids, ServiceClient client, HttpResponse antwort) =>
    DruckAsync($"api/druck/codes?{string.Join('&', [.. ids.Select(id => $"ids={id}"), .. auftragId is { } auftrag ? new[] { $"auftragId={auftrag}" } : []])}", client, antwort));
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

// Öffnet sich in einem eigenen Tab, deshalb steht dort auch eine Fehlermeldung.
static async Task<IResult> DruckAsync(string pfad, ServiceClient client, HttpResponse antwort)
{
    antwort.Headers.CacheControl = "no-store";
    antwort.Headers.XContentTypeOptions = "nosniff";
    try
    {
        var (inhalt, typ, dateiname) = await client.DateiAsync(pfad);
        var anzeige = new ContentDispositionHeaderValue("inline");
        anzeige.SetHttpFileName(dateiname);
        antwort.Headers.ContentDisposition = anzeige.ToString();
        return Results.File(inhalt, typ);
    }
    catch (ServiceFehler e)
    {
        return Results.Text(e.Message, "text/plain; charset=utf-8", statusCode: StatusCodes.Status502BadGateway);
    }
}
