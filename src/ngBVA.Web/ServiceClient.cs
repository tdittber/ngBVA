using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace ngBVA.Web;

/// <summary>Fehler mit einer Meldung, die der Benutzer sehen soll.</summary>
public class ServiceFehler(string meldung) : Exception(meldung);

/// <summary>Zugriff auf die REST-Schnittstelle. Alle Fehler kommen als <see cref="ServiceFehler"/>.</summary>
public class ServiceClient(HttpClient http)
{
    public async Task<T> HolenAsync<T>(string pfad)
    {
        using var antwort = await SendenAsync(HttpMethod.Get, pfad);
        return (await antwort.Content.ReadFromJsonAsync<T>())!;
    }

    public async Task<TeileSeite> TeileSuchenAsync(TeileSuche suche)
    {
        using var antwort = await SendenAsync(HttpMethod.Post, "api/teile/suche", suche);
        return (await antwort.Content.ReadFromJsonAsync<TeileSeite>())!;
    }

    public async Task<BuchungenSeite> BuchungenSuchenAsync(BuchungSuche suche)
    {
        using var antwort = await SendenAsync(HttpMethod.Post, "api/buchungen/suche", suche);
        return (await antwort.Content.ReadFromJsonAsync<BuchungenSeite>())!;
    }

    public async Task<int> AnlegenAsync(string pfad, object eingabe)
    {
        using var antwort = await SendenAsync(HttpMethod.Post, pfad, eingabe);
        return (await antwort.Content.ReadFromJsonAsync<NeueId>())!.Id;
    }

    public async Task<EingangErgebnis> EingangAsync(int auftragId, EingangEingabe eingabe)
    {
        using var antwort = await SendenAsync(HttpMethod.Post, $"api/auftraege/{auftragId}/eingang", eingabe);
        return (await antwort.Content.ReadFromJsonAsync<EingangErgebnis>())!;
    }

    /// <summary>Löst eine Aktion aus, die nichts zurückgibt.</summary>
    public async Task SendenAsync(string pfad, object eingabe) => (await SendenAsync(HttpMethod.Post, pfad, eingabe)).Dispose();

    public async Task HochladenAsync(string pfad, byte[] inhalt) =>
        (await SendenAsync(HttpMethod.Post, pfad, new ByteArrayContent(inhalt))).Dispose();

    /// <summary>Inhalt, Typ und Dateiname, z.B. eines Dokuments oder eines erzeugten PDFs.</summary>
    public async Task<(byte[] Inhalt, string Typ, string? Dateiname)> DateiAsync(string pfad)
    {
        using var antwort = await SendenAsync(HttpMethod.Get, pfad);
        var kopf = antwort.Content.Headers;
        return (await antwort.Content.ReadAsByteArrayAsync(), kopf.ContentType!.ToString(), kopf.ContentDisposition?.FileNameStar ?? kopf.ContentDisposition?.FileName);
    }

    public async Task AendernAsync(string pfad, object? eingabe = null) => (await SendenAsync(HttpMethod.Put, pfad, eingabe)).Dispose();

    public async Task LoeschenAsync(string pfad) => (await SendenAsync(HttpMethod.Delete, pfad)).Dispose();

    /// <summary>Legt ohne Id an, sonst ändert es. Liefert die Id.</summary>
    public async Task<int> SpeichernAsync(string pfad, int? id, object eingabe)
    {
        if (id is not { } vorhanden)
            return await AnlegenAsync(pfad, eingabe);
        await AendernAsync($"{pfad}/{vorhanden}", eingabe);
        return vorhanden;
    }

    private async Task<HttpResponseMessage> SendenAsync(HttpMethod methode, string pfad, object? inhalt = null)
    {
        using var anfrage = new HttpRequestMessage(methode, pfad);
        if (inhalt is not null)
            anfrage.Content = inhalt as HttpContent ?? JsonContent.Create(inhalt, inhalt.GetType());

        HttpResponseMessage antwort;
        try
        {
            antwort = await http.SendAsync(anfrage);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ServiceFehler("Der Service ist nicht erreichbar.");
        }
        if (antwort.IsSuccessStatusCode)
            return antwort;

        using (antwort)
            throw new ServiceFehler(await MeldungAsync(antwort));
    }

    private static async Task<string> MeldungAsync(HttpResponseMessage antwort)
    {
        try
        {
            if ((await antwort.Content.ReadFromJsonAsync<JsonNode>())?["detail"]?.GetValue<string>() is { Length: > 0 } detail)
                return detail;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or NotSupportedException or InvalidOperationException)
        {
            // Keine ProblemDetails: allgemeine Meldung unten.
        }
        return $"Der Service meldet einen Fehler ({(int)antwort.StatusCode}).";
    }
}
