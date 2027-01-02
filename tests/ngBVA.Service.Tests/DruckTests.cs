using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ngBVA.Druck;
using Testcontainers.PostgreSql;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ngBVA.Service.Tests;

/// <summary>Service mit echter Datenbank und echtem Druck-Container. Die Version entspricht docker-compose.yml.</summary>
public class DruckFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _datenbank = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private readonly IContainer _gotenberg = new ContainerBuilder("gotenberg/gotenberg:9.19.1").WithPortBinding(3000, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(3000).ForPath("/health"))).Build();
    private WebApplicationFactory<Program> _factory = null!;
    public HttpClient Http { get; private set; } = null!;
    public HttpClient OhneDruckdienst { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_datenbank.StartAsync(), _gotenberg.StartAsync());
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Ngbva", _datenbank.GetConnectionString())
            .UseSetting("Dokumente:Pfad", Path.Combine(Path.GetTempPath(), "ngbva-tests"))
            .UseSetting("Druck:Url", $"http://{_gotenberg.Hostname}:{_gotenberg.GetMappedPublicPort(3000)}/"));
        Http = _factory.CreateClient();
        OhneDruckdienst = _factory.WithWebHostBuilder(b => b.UseSetting("Druck:Url", "http://127.0.0.1:9/")).CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _gotenberg.DisposeAsync();
        await _datenbank.DisposeAsync();
    }
}

public class DruckTests(DruckFixture fixture) : IClassFixture<DruckFixture>
{
    // 120 x 40 Pixel, einfarbig.
    private static readonly byte[] _logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAHgAAAAoCAIAAAC6iKlyAAAAZklEQVR4nO3QQQkAIADAQD/GMoz9S9hCYR4swLgx19aFxvODTwINuhVo0K1Ag24FGnQr0KBbgQbdCjToVqBBtwINuhVo0K1Ag24FGnQr0KBbgQbdCjToVqBBtwINuhVo0K1Ag251AAO38OZRYXShAAAAAElFTkSuQmCC");
    private readonly HttpClient _http = fixture.Http;

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid().ToString("N")[..8]}";

    private async Task<int> NeuAsync(string pfad, object eingabe)
    {
        var antwort = await _http.PostAsJsonAsync(pfad, eingabe);
        Assert.True(antwort.StatusCode == HttpStatusCode.Created, $"{pfad}: {antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
        return (await antwort.Content.ReadFromJsonAsync<NeueId>())!.Id;
    }

    private async Task<List<string>> SeitenAsync(string pfad, string? ablegen = null)
    {
        var antwort = await _http.GetAsync(pfad);
        Assert.True(antwort.IsSuccessStatusCode, $"{pfad}: {antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
        Assert.Equal("application/pdf", antwort.Content.Headers.ContentType!.MediaType);
        var inhalt = await antwort.Content.ReadAsByteArrayAsync();
        // Zum Ansehen, wenn sich an der Vorlage etwas ändert.
        if (ablegen is not null && Environment.GetEnvironmentVariable("NGBVA_PDF_ORDNER") is { Length: > 0 } ordner)
            await File.WriteAllBytesAsync(Path.Combine(ordner, ablegen), inhalt);
        using var pdf = PdfDocument.Open(inhalt);
        // Kopf und Fuß reichen vom linken bis zum rechten Rand (15 mm) und überlappen den Inhalt nicht.
        foreach (var seite in pdf.GetPages())
        {
            var woerter = seite.GetWords().ToList();
            Assert.InRange(woerter.Min(w => w.BoundingBox.Left), 41, 50);
            Assert.InRange(woerter.MinBy(w => w.BoundingBox.Bottom)!.BoundingBox.Bottom, 10, 60);
            var kopfzeile = woerter.Where(w => w.Text == "Lagerort").MaxBy(w => w.BoundingBox.Bottom)!.BoundingBox;
            var datum = woerter.First(w => System.Text.RegularExpressions.Regex.IsMatch(w.Text, @"^\d\d\.\d\d\.\d{4}$") && w.BoundingBox.Left > 400).BoundingBox;
            Assert.True(datum.Bottom > kopfzeile.Top + 10);
        }
        return [.. pdf.GetPages().Select(s => ContentOrderTextExtractor.GetText(s))];
    }

    private static async Task AbgelehntAsync(HttpResponseMessage antwort, string meldung)
    {
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
    }

    [Fact]
    public async Task Stueckliste_wird_mit_Lagerorten_und_eigenem_Layout_gedruckt()
    {
        var familie = await NeuAsync("/api/familien", new FamilieEingabe(Name("F")));
        var (name, viel, wenig) = (Name("Prüfgerät"), Name("Viel"), Name("Wenig"));
        var (mit, ohne) = (await NeuAsync("/api/teile", new TeilEingabe(Name("Mit"), familie, "Elko 100 µF")), await NeuAsync("/api/teile", new TeilEingabe(Name("Ohne"), familie)));
        foreach (var (ort, menge) in new[] { (wenig, 3m), (viel, 9m) })
            await NeuAsync("/api/buchungen", new BuchungEingabe(mit, await NeuAsync("/api/lagerorte", new StammEingabe(ort)), Buchungsart.Zugang, menge, "test"));
        var (oben, unten) = (Name("Kat"), Name("SMT"));
        var kategorie = await NeuAsync("/api/stuecklistenkategorien", new StuecklisteKategorieEingabe(unten, await NeuAsync("/api/stuecklistenkategorien", new StuecklisteKategorieEingabe(oben))));
        var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(name, "Größere <b>Reparatur</b>", KategorieId: kategorie));
        await AbgelehntAsync(await _http.GetAsync($"/api/druck/stuecklisten/{liste}"), "noch keine Teile");
        await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(ohne, 1, "A1", "Lüfter defekt"));
        for (var i = 1; i <= 45; i++)
            await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(mit, 2.5m, $"C{i:00}"));

        // Ohne eigenes Layout gilt der Standard.
        var seiten = await SeitenAsync($"/api/druck/stuecklisten/{liste}", "standard.pdf");
        Assert.True(seiten.Count > 1);
        for (var i = 0; i < seiten.Count; i++)
        {
            Assert.Contains($"Seite {i + 1} von {seiten.Count}", seiten[i]);
            Assert.Contains("Stückliste", seiten[i]);
            Assert.Contains("Lagerort", seiten[i]);
        }
        Assert.Contains(name, seiten[0]);
        Assert.Contains("Größere <b>Reparatur</b>", seiten[0]);
        Assert.Contains($"{oben} / {unten}", seiten[0]);
        Assert.DoesNotContain(name, seiten[1]);
        Assert.Contains("2,5", seiten[0]);
        Assert.Contains("Elko 100 µF", seiten[0]);
        Assert.True(seiten[0].IndexOf(viel, StringComparison.Ordinal) is >= 0 and var erster && erster < seiten[0].IndexOf(wenig, StringComparison.Ordinal));
        // Teile mit Variante stehen hinter den immer benötigten.
        Assert.DoesNotContain("Lüfter defekt", seiten[0]);
        Assert.Contains("Lüfter defekt", seiten[^1]);

        var layout = await NeuAsync("/api/drucklayouts", new DrucklayoutEingabe(Name("Layout"), DruckDokument.Stueckliste, "Müßig & Söhne\nWerkstatt", "{Bezeichnung}", "{Datum} {Uhrzeit}",
            "<i>Fuß</i>", null, "{Seite}/{Seiten}"));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PostAsync($"/api/drucklayouts/{layout}/logo", new ByteArrayContent(_logo))).StatusCode);
        var eigene = await SeitenAsync($"/api/druck/stuecklisten/{liste}", "eigenes.pdf");
        Assert.Contains("Müßig & Söhne", eigene[1]);
        Assert.Contains(name, eigene[1]);
        Assert.Contains("<i>Fuß</i>", eigene[1]);
        Assert.Contains($"2/{eigene.Count}", eigene[1]);
        Assert.DoesNotContain("Seite 2 von", eigene[1]);
        Assert.Contains("Beispiel", (await SeitenAsync($"/api/druck/drucklayouts/{layout}"))[0]);

        // Ein zweites für dasselbe Dokument geht nicht, ein deaktiviertes gilt nicht mehr.
        await AbgelehntAsync(await _http.PostAsJsonAsync("/api/drucklayouts", new DrucklayoutEingabe(Name("Layout"), DruckDokument.Stueckliste)), "bereits vorhanden");
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/drucklayouts/{layout}", new DrucklayoutEingabe(Name("Layout"), AktivKz: false))).StatusCode);
        Assert.Contains("Seite 1 von", (await SeitenAsync($"/api/druck/stuecklisten/{liste}"))[0]);

        var ausfall = await fixture.OhneDruckdienst.GetAsync($"/api/druck/stuecklisten/{liste}");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ausfall.StatusCode);
        Assert.Contains("nicht erreichbar", (string)(await ausfall.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/druck/stuecklisten/999999")).StatusCode);
    }

    [Fact]
    public async Task Preisliste_einer_Kategorie_mit_Briefkopf_auf_der_ersten_Seite()
    {
        async Task<PdfDocument> PdfAsync(string pfad, string? ablegen = null)
        {
            var antwort = await _http.GetAsync(pfad);
            Assert.True(antwort.IsSuccessStatusCode, $"{pfad}: {antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
            var inhalt = await antwort.Content.ReadAsByteArrayAsync();
            if (ablegen is not null && Environment.GetEnvironmentVariable("NGBVA_PDF_ORDNER") is { Length: > 0 } ordner)
                await File.WriteAllBytesAsync(Path.Combine(ordner, ablegen), inhalt);
            return PdfDocument.Open(inhalt);
        }
        static string Text(UglyToad.PdfPig.Content.Page seite) => string.Join(' ', seite.GetWords().Select(w => w.Text));

        var (oben, unten, leer) = (Name("Oben"), Name("JCI"), Name("Leer"));
        var obenId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(oben, 1));
        var untenId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(unten, obenId));
        var leerId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(leer, 1));
        var lang = string.Join(' ', Enumerable.Range(1, 80).Select(i => $"Prüfwort{i}"));
        await NeuAsync("/api/leistungen", new LeistungEingabe("Ohne-Zahl", untenId, 1590));
        await NeuAsync("/api/leistungen", new LeistungEingabe("Zweite-Karte", obenId, 195.5m, ReparaturText: "Tausch <b>Elkos</b>", Reihenfolge: 20));
        await NeuAsync("/api/leistungen", new LeistungEingabe("Erste-Karte", untenId, 747, ReparaturText: lang, Reihenfolge: 10));
        for (var i = 0; i < 40; i++)
            await NeuAsync("/api/leistungen", new LeistungEingabe($"Karte-{i:00}", untenId, 100, Reihenfolge: 30 + i));
        await NeuAsync("/api/leistungen", new LeistungEingabe("Fremder-Akku", 2, 28));
        await NeuAsync("/api/leistungen", new LeistungEingabe("Inaktive-Karte", untenId, 28, AktivKz: false));

        // Ohne eigenes Layout gilt der Standard, sein Kopf steht auf jeder Seite.
        using (var standard = await PdfAsync($"/api/druck/preisliste?kategorieId={obenId}"))
            Assert.All(standard.GetPages(), s => Assert.Contains("Preisliste", Text(s)));

        await AbgelehntAsync(await _http.PostAsJsonAsync("/api/drucklayouts", new DrucklayoutEingabe(Name("Layout"), DruckDokument.Preisliste, "{Seite}", KopfErsteSeiteKz: true)), "nicht möglich");
        var layout = await NeuAsync("/api/drucklayouts", new DrucklayoutEingabe(Name("Layout"), DruckDokument.Preisliste, "Testfirma\nMusterweg 1", null, "Telefon 0000",
            "Stand {Monat}, Preise zuzüglich 19 % Mehrwertsteuer", null, "{Seite}/{Seiten}", KopfErsteSeiteKz: true));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PostAsync($"/api/drucklayouts/{layout}/logo", new ByteArrayContent(_logo))).StatusCode);

        using var pdf = await PdfAsync($"/api/druck/preisliste?kategorieId={obenId}", "preisliste.pdf");
        var seiten = pdf.GetPages().ToList();
        Assert.True(seiten.Count > 1);
        var texte = seiten.ConvertAll(Text);
        Assert.Contains("Testfirma", texte[0]);
        Assert.Contains("Telefon 0000", texte[0]);
        // Das Logo steht groß und nur auf der ersten Seite, 30 mm sind 85 Punkte.
        Assert.InRange(Assert.Single(seiten[0].GetImages()).BoundingBox.Height, 80, 90);
        foreach (var (i, seite) in seiten.Index())
        {
            Assert.Contains("Bezeichnung Art Beschreibung Preis", texte[i]);
            Assert.Contains("Stand " + Zeit.Monat(DateTime.UtcNow), texte[i]);
            Assert.Contains($"{i + 1}/{seiten.Count}", texte[i]);
            if (i == 0)
                continue;
            Assert.DoesNotContain("Testfirma", texte[i]);
            Assert.Empty(seite.GetImages());
            Assert.True(seite.GetWords().Max(w => w.BoundingBox.Top) > 780, "Ab der zweiten Seite beginnt die Tabelle oben.");
        }
        var alles = string.Join(' ', texte);
        int Stelle(string text) => alles.IndexOf(text, StringComparison.Ordinal) is >= 0 and var stelle ? stelle : throw new Xunit.Sdk.XunitException($"{text} fehlt");
        Assert.True(Stelle("Erste-Karte") < Stelle("Zweite-Karte") && Stelle("Zweite-Karte") < Stelle("Karte-00") && Stelle("Karte-39") < Stelle("Ohne-Zahl"));
        Assert.All(lang.Split(' '), wort => Assert.Contains(wort, alles));
        Assert.Contains("<b>Elkos</b>", alles);
        Assert.Contains("195,50", alles);
        Assert.Contains("1.590,00", alles);
        Assert.DoesNotContain("Fremder-Akku", alles);
        Assert.DoesNotContain("Inaktive-Karte", alles);

        using (var alle = await PdfAsync("/api/druck/preisliste"))
            Assert.Contains("Fremder-Akku", string.Join(' ', alle.GetPages().Select(Text)));
        using (var vorschau = await PdfAsync($"/api/druck/drucklayouts/{layout}"))
            Assert.Contains("Beispielkarte", Text(vorschau.GetPage(1)));
        await AbgelehntAsync(await _http.GetAsync($"/api/druck/preisliste?kategorieId={leerId}"), "keine aktiven Leistungen");
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/druck/preisliste?kategorieId=999999")).StatusCode);
    }

    [Fact]
    public async Task Standardlayout_bleibt_aktiv_und_prueft_seine_Texte()
    {
        async Task<DrucklayoutDto> StandardAsync() => (await _http.GetFromJsonAsync<List<DrucklayoutDto>>("/api/drucklayouts"))!.Single(l => l.Dokument is null);
        var standard = await StandardAsync();
        Assert.Equal("Seite {Seite} von {Seiten}", standard.FussRechts);
        Task<HttpResponseMessage> Aendern(string? mitte = null, bool? aktiv = null) => _http.PutAsJsonAsync($"/api/drucklayouts/{standard.Id}",
            new DrucklayoutEingabe(standard.Bezeichnung, null, null, mitte ?? standard.KopfMitte, standard.KopfRechts, null, null, standard.FussRechts, aktiv));

        await AbgelehntAsync(await Aendern(aktiv: false), "nicht deaktiviert");
        await AbgelehntAsync(await Aendern("{Firma}"), "{Firma}");
        await AbgelehntAsync(await Aendern(new string('x', DruckTexte.MaxZeichen + 1)), "höchstens");
        await AbgelehntAsync(await Aendern("1\n2\n3\n4\n5\n6\n7"), "höchstens");
        await AbgelehntAsync(await _http.PostAsJsonAsync("/api/drucklayouts", new DrucklayoutEingabe("Zweiter Standard")), "Dokument wählen");
        Assert.Equal(HttpStatusCode.NoContent, (await Aendern("{Titel} { frei")).StatusCode);
        Assert.Equal("{Titel} { frei", (await StandardAsync()).KopfMitte);
        Assert.Equal(HttpStatusCode.NoContent, (await Aendern()).StatusCode);

        Task<HttpResponseMessage> Logo(byte[] inhalt, int? id = null) => _http.PostAsync($"/api/drucklayouts/{id ?? standard.Id}/logo", new ByteArrayContent(inhalt));
        await AbgelehntAsync(await Logo([.. "%PDF-1.7"u8]), "kein Bild");
        await AbgelehntAsync(await Logo([.. _logo, .. new byte[DruckTexte.MaxLogoBytes]]), "größer als 1 MB");
        Assert.Equal(HttpStatusCode.NotFound, (await Logo(_logo, 999999)).StatusCode);
        await Logo(_logo);
        var erstes = (await StandardAsync()).LogoId;
        await Logo(_logo);
        Assert.True((await StandardAsync()).LogoId > erstes);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/drucklayouts/{standard.Id}/logo")).StatusCode);
        // Auch das zuerst ersetzte Logo taucht nicht wieder auf.
        Assert.Null((await StandardAsync()).LogoId);
    }

    /// <summary>Auftrag mit neu eingegangenen Komponenten. Liefert die Ids der Lebensläufe.</summary>
    private async Task<(int Auftrag, List<int> Ids)> EingangAsync(int anzahl)
    {
        var kuerzel = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var kunde = await NeuAsync("/api/kunden", new KundeEingabe(Name("Kunde"), new(kuerzel, Rechnungsverfahren: Rechnungsverfahren.Papier)));
        var auftrag = await NeuAsync("/api/auftraege", new AuftragEingabe(kunde));
        var pos = await NeuAsync($"/api/auftraege/{auftrag}/positionen", new AuftragPosEingabe(await NeuAsync("/api/leistungen", new LeistungEingabe(Name("L"), 1, 10, Kuerzel: "8AT16")), 30));
        if (anzahl == 0)
            return (auftrag, []);
        var antwort = await _http.PostAsJsonAsync($"/api/auftraege/{auftrag}/eingang", new EingangEingabe([.. Enumerable.Repeat(new EingangNeu(pos), anzahl)], [], "test"));
        return (auftrag, (await antwort.Content.ReadFromJsonAsync<EingangErgebnis>())!.NeueIds);
    }

    [Fact]
    public async Task Codes_eines_Auftrags_als_Blatt_mit_24_Feldern()
    {
        async Task<List<string>> BlattAsync(string abfrage)
        {
            var antwort = await _http.GetAsync($"/api/druck/codes?{abfrage}");
            Assert.True(antwort.IsSuccessStatusCode, await antwort.Content.ReadAsStringAsync());
            var inhalt = await antwort.Content.ReadAsByteArrayAsync();
            if (Environment.GetEnvironmentVariable("NGBVA_PDF_ORDNER") is { Length: > 0 } ordner)
                await File.WriteAllBytesAsync(Path.Combine(ordner, $"codes-{(abfrage.StartsWith("ids") ? "einzeln" : "auftrag")}.pdf"), inhalt);
            using var pdf = PdfDocument.Open(inhalt);
            Assert.All(pdf.GetPages(), s => Assert.Equal((595, 842), ((int)s.Width, (int)Math.Round(s.Height))));
            // Die Kennung darf umbrechen.
            return [.. pdf.GetPages().Select(s => string.Concat(s.Letters.Select(l => l.Value)).Replace(" ", ""))];
        }
        var (auftrag, ids) = await EingangAsync(25);
        var kennungen = (await _http.GetFromJsonAsync<List<LebenslaufDto>>("/api/lebenslaeufe"))!.Where(k => k.AuftragId == auftrag).Select(k => k.Kennung).ToList();
        Assert.Equal(25, kennungen.Count);
        var seiten = await BlattAsync($"auftragId={auftrag}");
        Assert.Equal(2, seiten.Count);
        Assert.Equal(24, kennungen.Count(k => seiten[0].Contains(k)));
        Assert.Equal(kennungen[24], seiten[1]);
        Assert.Equal([kennungen[3]], await BlattAsync($"ids={ids[3]}"));
        Assert.Equal(2, kennungen.Count((await BlattAsync($"ids={ids[3]}&ids={ids[4]}"))[0].Contains));
        await AbgelehntAsync(await _http.GetAsync($"/api/druck/codes?auftragId={(await EingangAsync(0)).Auftrag}"), "noch keine Codes");
    }

    [Fact]
    public async Task Ohne_Druckdienst_bleiben_die_Lebenslaeufe_erhalten()
    {
        var (auftrag, _) = await EingangAsync(1);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await fixture.OhneDruckdienst.GetAsync($"/api/druck/codes?auftragId={auftrag}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync($"/api/druck/codes?auftragId={auftrag}")).StatusCode);
    }
}

public class VorlagenTests
{
    [Fact]
    public async Task Platzhalter_in_der_Bezeichnung_bleiben_Text_und_der_Rand_waechst_mit()
    {
        var vorlagen = new Vorlagen(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);
        var utc = new DateTime(2026, 12, 30, 23, 30, 0, DateTimeKind.Utc);
        Task<DruckHtml> Erzeugen(string? kopf, string? logo = null) => vorlagen.ErzeugenAsync<StuecklisteInhalt>(new("Stückliste", "Netzteil {Datum}", utc),
            new(1, "x", null, kopf, null, null, null, null, "Seite {Seite} von {Seiten}", true), logo,
            new() { ["Kopf"] = new StuecklisteDto(1, "Netzteil", null, true), ["Positionen"] = new List<DruckPosition> { new("C1", "T", null, [], 1, null) } });

        var html = await Erzeugen("{Bezeichnung}|{Datum} {Uhrzeit}");
        Assert.Contains("Netzteil {Datum}|31.12.2026 00:30", html.Kopf);
        Assert.Contains("Seite <span class=\"pageNumber\"></span> von <span class=\"totalPages\"></span>", html.Fuss);
        Assert.Contains("–", WebUtility.HtmlDecode(html.Inhalt));
        Assert.True((await Erzeugen("a\nb\nc")).RandOben > (await Erzeugen("a")).RandOben);
        Assert.True((await Erzeugen("a", "data:,")).RandOben > (await Erzeugen("a")).RandOben);
    }
}
