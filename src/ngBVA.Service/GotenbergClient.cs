using System.Globalization;
using System.Text;
using ngBVA.Druck;

namespace ngBVA.Service;

/// <summary>Das Umwandeln in PDF ist gescheitert. Die Meldung ist für den Benutzer bestimmt.</summary>
public class DruckFehler(string meldung, Exception? ursache = null) : Exception(meldung, ursache);

/// <summary>Wandelt HTML im Druck-Container in PDF um.</summary>
public class GotenbergClient(HttpClient http, ILogger<GotenbergClient> protokoll)
{
    public async Task<byte[]> AlsPdfAsync(DruckHtml html, CancellationToken ct = default)
    {
        using var formular = new MultipartFormDataContent();
        void Datei(string name, string inhalt) => formular.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(inhalt)), "files", name);
        void Feld(string name, string wert) => formular.Add(new StringContent(wert), name);
        string Mm(decimal wert) => wert.ToString(CultureInfo.InvariantCulture) + "mm";
        // Die Dateinamen gibt Gotenberg vor.
        Datei("index.html", html.Inhalt);
        if (html.Kopf is not null)
            Datei("header.html", html.Kopf);
        if (html.Fuss is not null)
            Datei("footer.html", html.Fuss);
        Feld("paperWidth", Mm(210));
        Feld("paperHeight", Mm(297));
        Feld("marginTop", Mm(html.RandOben));
        Feld("marginBottom", Mm(html.RandUnten));
        Feld("marginLeft", Mm(html.RandSeiten));
        Feld("marginRight", Mm(html.RandSeiten));
        Feld("printBackground", "true");

        try
        {
            using var antwort = await http.PostAsync("forms/chromium/convert/html", formular, ct);
            if (antwort.IsSuccessStatusCode)
                return await antwort.Content.ReadAsByteArrayAsync(ct);
            protokoll.LogError("Gotenberg meldet {Status}: {Text}", (int)antwort.StatusCode, await antwort.Content.ReadAsStringAsync(ct));
        }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new DruckFehler("Der Druckdienst ist nicht erreichbar.", e);
        }
        throw new DruckFehler("Der Druckdienst konnte das Dokument nicht erzeugen.");
    }
}
