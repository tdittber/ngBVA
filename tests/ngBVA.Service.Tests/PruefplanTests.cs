using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace ngBVA.Service.Tests;

public class PruefplanTests(ServiceFixture fixture) : IClassFixture<ServiceFixture>
{
    private const string Pfad = "/api/pruefplaene";
    private readonly HttpClient _http = fixture.Http;

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";

    private async Task<int> NeuAsync(string pfad, object eingabe)
    {
        var antwort = await _http.PostAsJsonAsync(pfad, eingabe);
        Assert.True(antwort.StatusCode == HttpStatusCode.Created, $"{pfad}: {antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
        return (await antwort.Content.ReadFromJsonAsync<NeueId>())!.Id;
    }

    private static async Task AbgelehntAsync(HttpResponseMessage antwort, string meldung)
    {
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
    }

    private Task<int> LeistungAsync(int kategorie = 1) => NeuAsync("/api/leistungen", new LeistungEingabe(Name("L"), kategorie, 195));
    private async Task<PruefplanDto?> ZeileAsync(int leistung, bool auchInaktive = false) =>
        (await _http.GetFromJsonAsync<List<PruefplanDto>>($"{Pfad}?auchInaktive={auchInaktive}"))!.SingleOrDefault(p => p.LeistungId == leistung);
    private async Task<PruefplanDetail> DetailAsync(int leistung) => (await _http.GetFromJsonAsync<PruefplanDetail>($"{Pfad}/{leistung}"))!;
    private Task<HttpResponseMessage> KopfAsync(int leistung, PruefplanEingabe e) => _http.PutAsJsonAsync($"{Pfad}/{leistung}", e);

    private Task<HttpResponseMessage> SendenAsync(int leistung, PruefschrittEingabe e) => _http.PostAsJsonAsync($"{Pfad}/{leistung}/schritte", e);
    private Task<int> SchrittAsync(int leistung, PruefschrittEingabe e) => NeuAsync($"{Pfad}/{leistung}/schritte", e);
    private async Task<(int Katalog, int Einheit)> EinheitAsync()
    {
        var katalog = await NeuAsync("/api/einheitkataloge", new StammEingabe(Name("K")));
        return (katalog, await NeuAsync($"/api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("V", 1)));
    }

    [Fact]
    public async Task Pruefplan_entsteht_beim_ersten_Speichern()
    {
        var leistung = await LeistungAsync();
        var leer = (await ZeileAsync(leistung))!;
        Assert.Equal((0, false), (leer.Schritte, leer.EingangspruefungKz));
        Assert.Null(leer.GeaendertAm);
        Assert.Empty((await DetailAsync(leistung)).Schritte);

        var vorher = DateTime.UtcNow.AddSeconds(-5);
        Assert.Equal(HttpStatusCode.NoContent, (await KopfAsync(leistung, new(true, " td "))).StatusCode);
        var zeile = (await ZeileAsync(leistung))!;
        Assert.Equal((true, "td"), (zeile.EingangspruefungKz, zeile.GeaendertVon));
        Assert.InRange(zeile.GeaendertAm!.Value, vorher, DateTime.UtcNow.AddSeconds(5));
        await AbgelehntAsync(await KopfAsync(leistung, new(false, " ")), "Benutzer");
        Assert.True((await ZeileAsync(leistung))!.EingangspruefungKz);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Nur_Reparaturen_haben_einen_Pruefplan(int kategorie)
    {
        var leistung = await LeistungAsync(kategorie);
        Assert.Null(await ZeileAsync(leistung));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"{Pfad}/{leistung}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await KopfAsync(leistung, new(true, "td"))).StatusCode);
    }

    [Fact]
    public async Task Leistung_mit_Pruefplan_bleibt_eine_Reparatur()
    {
        var (mit, ohne) = (await LeistungAsync(), await LeistungAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await KopfAsync(mit, new(true, "td"))).StatusCode);
        Task<HttpResponseMessage> AendernAsync(int id, int kategorie, bool aktiv = true) =>
            _http.PutAsJsonAsync($"/api/leistungen/{id}", new LeistungEingabe(Name("L"), kategorie, 10, AktivKz: aktiv));
        await AbgelehntAsync(await AendernAsync(mit, 2), "Prüfplan");
        Assert.Equal(HttpStatusCode.NoContent, (await AendernAsync(ohne, 2)).StatusCode);
        // Deaktiviert ist sie nur noch mit auchInaktive zu sehen, der Prüfplan bleibt.
        Assert.Equal(HttpStatusCode.NoContent, (await AendernAsync(mit, 1, aktiv: false)).StatusCode);
        Assert.Null(await ZeileAsync(mit));
        Assert.True((await ZeileAsync(mit, auchInaktive: true))!.EingangspruefungKz);
    }

    [Fact]
    public async Task Schritte_werden_geprueft()
    {
        var (leistung, (_, volt)) = (await LeistungAsync(), await EinheitAsync());
        PruefschrittEingabe Messend(decimal? von, decimal? bis, int? einheit) => new("Spannung", Pruefart.Messend, "td", null, von, bis, einheit);
        foreach (var (eingabe, meldung) in new[]
        {
            (Messend(null, null, volt), "Grenze"), (Messend(1, 2, null), "Einheit"), (Messend(2, 1, volt), "nicht größer"),
            (new("Sicht", Pruefart.Attributiv, "td", UntereGrenze: 1), "messenden"), (new("Sicht", Pruefart.Attributiv, "td", EinheitId: volt), "messenden"),
            (new(" ", Pruefart.Attributiv, "td"), "Bezeichnung"), (new("Sicht", Pruefart.Attributiv, ""), "Benutzer"), (new("Sicht", (Pruefart)9, "td"), "Art"),
        })
            await AbgelehntAsync(await SendenAsync(leistung, eingabe), meldung);
        // Ein abgelehnter Schritt legt auch keinen Plan an.
        Assert.Null((await ZeileAsync(leistung))!.GeaendertAm);

        foreach (var gueltig in new[] { Messend(23.5m, null, volt), Messend(null, -5, volt), Messend(5, 5, volt) })
            await SchrittAsync(leistung, gueltig);
        var schritte = (await DetailAsync(leistung)).Schritte;
        Assert.Equal([(23.5m, null), (null, -5m), (5m, 5m)], schritte.Select(s => (s.UntereGrenze, s.ObereGrenze)));
        Assert.All(schritte, s => Assert.Equal("V", s.Einheit));
        Assert.Equal(3, (await ZeileAsync(leistung))!.Schritte);
    }

    [Fact]
    public async Task Schritte_lassen_sich_aendern_verschieben_und_deaktivieren()
    {
        var (leistung, (_, volt)) = (await LeistungAsync(), await EinheitAsync());
        var ids = new List<int>();
        foreach (var name in new[] { "A", "B", "C" })
            ids.Add(await SchrittAsync(leistung, new(name, Pruefart.Messend, "td", "Klemme 1", 1, 2, volt)));
        async Task<string> FolgeAsync() => string.Concat((await DetailAsync(leistung)).Schritte.Select(s => s.AktivKz ? s.Bezeichnung : s.Bezeichnung.ToLowerInvariant()));
        Task<HttpResponseMessage> SchiebenAsync(int id, bool hoch) => _http.PutAsJsonAsync($"{Pfad}/{leistung}/schritte/{id}/position", new VerschiebenEingabe(hoch, "schieber"));
        Task<HttpResponseMessage> AktivAsync(int id, string name, bool aktiv) =>
            _http.PutAsJsonAsync($"{Pfad}/{leistung}/schritte/{id}", new PruefschrittEingabe(name, Pruefart.Attributiv, "td", AktivKz: aktiv));

        Assert.Equal(HttpStatusCode.NoContent, (await SchiebenAsync(ids[2], true)).StatusCode);
        Assert.Equal("ACB", await FolgeAsync());
        Assert.Equal("schieber", (await ZeileAsync(leistung))!.GeaendertVon);
        Assert.Equal(HttpStatusCode.NoContent, (await SchiebenAsync(ids[0], true)).StatusCode);
        Assert.Equal("ACB", await FolgeAsync());

        // Inaktive stehen am Ende und werden beim Verschieben übersprungen.
        Assert.Equal(HttpStatusCode.NoContent, (await AktivAsync(ids[2], "C", false)).StatusCode);
        Assert.Equal("ABc", await FolgeAsync());
        await SchiebenAsync(ids[1], true);
        Assert.Equal("BAc", await FolgeAsync());
        await AktivAsync(ids[2], "C", true);
        Assert.Equal("BAC", await FolgeAsync());
        Assert.Null((await DetailAsync(leistung)).Schritte[2].EinheitId);

        Assert.Equal(HttpStatusCode.NotFound, (await SchiebenAsync(0, true)).StatusCode);
        var andere = await LeistungAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/{andere}/schritte/{ids[0]}", new PruefschrittEingabe("A", Pruefart.Attributiv, "td"))).StatusCode);
        Assert.Null((await ZeileAsync(andere))!.GeaendertAm);
    }

    [Fact]
    public async Task Gleichzeitiges_erstes_Speichern_ergibt_einen_Plan()
    {
        var leistung = await LeistungAsync();
        await Task.WhenAll(Enumerable.Range(1, 8).Select(i => SchrittAsync(leistung, new($"S{i}", Pruefart.Attributiv, "td"))));
        Assert.Equal(8, (await DetailAsync(leistung)).Schritte.Select(s => s.Bezeichnung).Distinct().Count());
    }

    [Fact]
    public async Task Verwendete_Einheit_kann_nicht_geloescht_werden()
    {
        var (leistung, (katalog, volt)) = (await LeistungAsync(), await EinheitAsync());
        await SchrittAsync(leistung, new("Spannung", Pruefart.Messend, "td", null, 1, null, volt));
        await AbgelehntAsync(await _http.DeleteAsync($"/api/einheitkataloge/{katalog}/einheiten/{volt}"), "Prüfschritt");
    }

    [Fact]
    public async Task Dokumente_an_Plan_und_Schritt_zaehlen_als_Aenderung()
    {
        var leistung = await LeistungAsync();
        Task<HttpResponseMessage> AnhaengenAsync(string ziel, string? benutzer) =>
            _http.PostAsync($"{Pfad}/{leistung}{ziel}/dokumente?art=Pdf&name=Anweisung{(benutzer is null ? null : $"&benutzer={benutzer}")}", new ByteArrayContent([.. "%PDF-1.7"u8]));
        async Task<string?> VonAsync() => (await ZeileAsync(leistung))!.GeaendertVon;

        // Ohne Prüfplan gibt es noch kein Ziel.
        Assert.Equal(HttpStatusCode.NotFound, (await AnhaengenAsync("", "a")).StatusCode);
        var schritt = await SchrittAsync(leistung, new("Sicht", Pruefart.Attributiv, "td"));
        await AbgelehntAsync(await AnhaengenAsync("", null), "Benutzer");
        Assert.Empty((await DetailAsync(leistung)).Dokumente);

        Assert.Equal(HttpStatusCode.Created, (await AnhaengenAsync("", "a")).StatusCode);
        Assert.Equal("a", await VonAsync());
        Assert.Equal(HttpStatusCode.Created, (await AnhaengenAsync($"/schritte/{schritt}", "b")).StatusCode);
        Assert.Equal("b", await VonAsync());
        var detail = await DetailAsync(leistung);
        var (amPlan, amSchritt) = (Assert.Single(detail.Dokumente).Id, Assert.Single(Assert.Single(detail.Schritte).Dokumente).Id);

        await AbgelehntAsync(await _http.PutAsJsonAsync($"/api/dokumente/{amPlan}", new DokumentAenderung("Neu")), "Benutzer");
        Assert.Equal("Anweisung", (await DetailAsync(leistung)).Dokumente[0].Name);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/dokumente/{amPlan}?benutzer=c", new DokumentAenderung("Neu"))).StatusCode);
        Assert.Equal("c", await VonAsync());
        await AbgelehntAsync(await _http.DeleteAsync($"/api/dokumente/{amSchritt}"), "Benutzer");
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/dokumente/{amSchritt}?benutzer=d")).StatusCode);
        Assert.Equal("d", await VonAsync());
        Assert.Empty((await DetailAsync(leistung)).Schritte[0].Dokumente);
    }

    [Fact]
    public async Task Auswahl_der_Einheiten_nur_aus_aktiven_Katalogen()
    {
        var (katalog, volt) = await EinheitAsync();
        async Task<bool> DabeiAsync() => (await _http.GetFromJsonAsync<List<EinheitAuswahl>>("/api/einheitkataloge/einheiten"))!.Exists(e => e.Id == volt);
        Assert.True(await DabeiAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/einheitkataloge/{katalog}", new StammEingabe(Name("K"), false))).StatusCode);
        Assert.False(await DabeiAsync());
    }
}
