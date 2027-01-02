using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Service.Tests;

public class LebenslaufTests(ServiceFixture fixture) : IClassFixture<ServiceFixture>
{
    private const string Pfad = "/api/lebenslaeufe";
    private static int _zaehler;
    private readonly HttpClient _http = fixture.Http;

    private record Testauftrag(int Id, int Pos, int Kunde, int Leistung, string Kuerzel);

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";
    private static string Kuerzel() => Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
    /// <summary>Jede Nummer kommt in den Tests nur einmal vor.</summary>
    private static string VonHand() => $"20240315{Interlocked.Increment(ref _zaehler):000}";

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

    private Task<int> KundeAsync(string kuerzel) => NeuAsync("/api/kunden", new KundeEingabe(Name("Kunde"), new(kuerzel, Rechnungsverfahren: Rechnungsverfahren.Papier)));
    private Task<int> LeistungAsync(string? kuerzel = "8AT16", int kategorie = 1, string? name = null) =>
        NeuAsync("/api/leistungen", new LeistungEingabe(name ?? Name("L"), kategorie, 195, Kuerzel: kuerzel));

    private async Task<Testauftrag> AuftragAsync(decimal menge = 4, int? kunde = null, int? leistung = null)
    {
        var kuerzel = Kuerzel();
        var (k, l) = (kunde ?? await KundeAsync(kuerzel), leistung ?? await LeistungAsync());
        var id = await NeuAsync("/api/auftraege", new AuftragEingabe(k));
        return new(id, await PositionAsync(id, l, menge), k, l, kuerzel);
    }

    private Task<int> PositionAsync(int auftrag, int leistung, decimal menge = 1) => NeuAsync($"/api/auftraege/{auftrag}/positionen", new AuftragPosEingabe(leistung, menge));

    private Task<HttpResponseMessage> EingangSendenAsync(int auftrag, EingangEingabe e) => _http.PostAsJsonAsync($"/api/auftraege/{auftrag}/eingang", e);
    private Task<HttpResponseMessage> EingangSendenAsync(int auftrag, params EingangNeu[] neue) => EingangSendenAsync(auftrag, new EingangEingabe([.. neue], [], "test"));

    private async Task<List<int>> EingangAsync(int auftrag, EingangEingabe e)
    {
        var antwort = await EingangSendenAsync(auftrag, e);
        Assert.True(antwort.IsSuccessStatusCode, await antwort.Content.ReadAsStringAsync());
        return (await antwort.Content.ReadFromJsonAsync<EingangErgebnis>())!.NeueIds;
    }
    private Task<List<int>> EingangAsync(int auftrag, params EingangNeu[] neue) => EingangAsync(auftrag, new EingangEingabe([.. neue], [], "test"));

    private async Task<List<LebenslaufDto>> AlleAsync() => (await _http.GetFromJsonAsync<List<LebenslaufDto>>(Pfad))!;
    private async Task<LebenslaufDto> SatzAsync(int id) => (await AlleAsync()).Single(k => k.Id == id);
    private async Task<List<VorgangDto>> VorgaengeAsync(int id) => (await _http.GetFromJsonAsync<LebenslaufDetail>($"{Pfad}/{id}"))!.Vorgaenge;
    private async Task<AuftragDto> AuftragSatzAsync(int id) => (await _http.GetFromJsonAsync<List<AuftragDto>>("/api/auftraege"))!.Single(a => a.Id == id);
    private async Task<AuftragDetail> AuftragDetailAsync(int id) => (await _http.GetFromJsonAsync<AuftragDetail>($"/api/auftraege/{id}"))!;
    private async Task StatusAsync(Testauftrag a, AuftragStatus status) =>
        Assert.Equal(HttpStatusCode.NoContent, (await StatusSendenAsync(a, status)).StatusCode);
    private Task<HttpResponseMessage> StatusSendenAsync(Testauftrag a, AuftragStatus status) =>
        _http.PutAsJsonAsync($"/api/auftraege/{a.Id}", new AuftragEingabe(a.Kunde, status, Benutzer: "versender"));

    [Fact]
    public async Task Eingang_legt_Lebenslaeufe_mit_Nummer_und_Bezug_an()
    {
        var a = await AuftragAsync();
        var (vorher, vonHand) = (await AuftragSatzAsync(a.Id), VonHand());
        var ids = await EingangAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos, vonHand), new(a.Pos));
        Assert.Equal(3, ids.Count);
        foreach (var id in ids)
        {
            var satz = await SatzAsync(id);
            Assert.Equal(($"{a.Kuerzel}-8AT16-{satz.Nummer}", a.Id, vorher.Nummer, Vorgangsart.Eingang), (satz.Kennung, satz.AuftragId, satz.AuftragNummer, satz.LetzterVorgang));
            var vorgang = Assert.Single(await VorgaengeAsync(id));
            Assert.Equal((Vorgangsart.Eingang, "test", a.Id, (Garantie?)null), (vorgang.Art, vorgang.Benutzer, vorgang.AuftragId, vorgang.Garantie));
        }
        Assert.Equal(vonHand, (await SatzAsync(ids[1])).Nummer);
        Assert.Matches(@"^\d{11}$", (await SatzAsync(ids[0])).Nummer);
        var nachher = await AuftragSatzAsync(a.Id);
        Assert.Equal(AuftragStatus.InArbeit, nachher.Status);
        Assert.True(nachher.StatusSeit > vorher.StatusSeit);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"{Pfad}/999999")).StatusCode);
        Assert.Equal(2, (await _http.GetFromJsonAsync<List<string>>($"{Pfad}/nummern?anzahl=2"))!.Count);
    }

    [Fact]
    public async Task Eingang_wird_ganz_oder_gar_nicht_gespeichert()
    {
        var (a, anderer, nummer) = (await AuftragAsync(), await AuftragAsync(), VonHand());
        await EingangAsync(anderer.Id, new EingangNeu(anderer.Pos, nummer));
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos, nummer)), "bereits vergeben");
        var doppelt = VonHand();
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(a.Pos, doppelt), new(a.Pos, doppelt)), "bereits vergeben");
        Assert.DoesNotContain(await AlleAsync(), k => k.AuftragId == a.Id);
        Assert.Equal(AuftragStatus.Beauftragt, (await AuftragSatzAsync(a.Id)).Status);
    }

    [Fact]
    public async Task Eingang_prueft_Auftrag_Position_und_Kuerzel()
    {
        var (a, fremd, ohneName) = (await AuftragAsync(), await AuftragAsync(), Name("Ohne"));
        await AbgelehntAsync(await EingangSendenAsync(a.Id), "mindestens eine Komponente");
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangEingabe([new(a.Pos)], [], " ")), "Benutzer");
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(fremd.Pos)), "gehört nicht zu diesem Auftrag");
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(await PositionAsync(a.Id, await LeistungAsync(null, 2)))), "Reparatur");
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(await PositionAsync(a.Id, await LeistungAsync(null, name: ohneName)))), ohneName);
        Assert.Equal(HttpStatusCode.NotFound, (await EingangSendenAsync(999999, new EingangNeu(a.Pos))).StatusCode);
        await StatusAsync(a, AuftragStatus.Abgerechnet);
        await AbgelehntAsync(await EingangSendenAsync(a.Id, new EingangNeu(a.Pos)), "abgeschlossen");
    }

    [Fact]
    public async Task Standort_nutzt_das_Kuerzel_des_Hauptkunden()
    {
        var kuerzel = Kuerzel();
        var werk = await NeuAsync("/api/kunden", new KundeEingabe("Werk", new(), await KundeAsync(kuerzel)));
        var a = await AuftragAsync(kunde: werk);
        Assert.StartsWith($"{kuerzel}-8AT16-", (await SatzAsync((await EingangAsync(a.Id, new EingangNeu(a.Pos)))[0])).Kennung);
    }

    [Fact]
    public async Task Gleichzeitige_Eingaenge_erhalten_verschiedene_Nummern()
    {
        var auftraege = new List<Testauftrag>();
        for (var i = 0; i < 8; i++)
            auftraege.Add(await AuftragAsync());
        var ids = (await Task.WhenAll(auftraege.Select(a => EingangAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos))))).SelectMany(x => x).ToList();
        Assert.Equal(16, (await AlleAsync()).Where(k => ids.Contains(k.Id)).Select(k => k.Nummer).Distinct().Count());
    }

    private Task<List<int>> BekanntAsync(int auftrag, params EingangBekannt[] bekannte) => EingangAsync(auftrag, new EingangEingabe([], [.. bekannte], "test"));
    private Task<HttpResponseMessage> BekanntSendenAsync(int auftrag, params EingangBekannt[] bekannte) => EingangSendenAsync(auftrag, new EingangEingabe([], [.. bekannte], "test"));
    private Task<HttpResponseMessage> VorgangAendernAsync(int id, int vorgang, VorgangEingabe e) => _http.PutAsJsonAsync($"{Pfad}/{id}/vorgaenge/{vorgang}", e);
    private Task<HttpResponseMessage> ZuruecknehmenAsync(int id, int vorgang) => _http.DeleteAsync($"{Pfad}/{id}/vorgaenge/{vorgang}");

    /// <summary>Komponenten, die schon einmal bei uns waren und wieder versendet sind.</summary>
    private async Task<(Testauftrag Auftrag, List<int> Ids)> VersendetAsync(int anzahl = 1)
    {
        var a = await AuftragAsync();
        var ids = await EingangAsync(a.Id, [.. Enumerable.Range(0, anzahl).Select(_ => new EingangNeu(a.Pos))]);
        await StatusAsync(a, AuftragStatus.Versendet);
        return (a, ids);
    }

    [Fact]
    public async Task Freier_Vorschlag_gilt_ein_vergebener_wird_ersetzt()
    {
        var (a, frei, vergeben) = (await AuftragAsync(), VonHand(), VonHand());
        await EingangAsync(a.Id, new EingangNeu(a.Pos, vergeben));
        var ids = await EingangAsync(a.Id, new EingangNeu(a.Pos, vergeben, true), new(a.Pos, frei, true));
        Assert.Equal(frei, (await SatzAsync(ids[1])).Nummer);
        Assert.StartsWith(Zeit.Tag(DateTime.UtcNow).ToString("yyyyMMdd"), (await SatzAsync(ids[0])).Nummer);
        // Eine Nummer von Hand geht vor, auch wenn der gleiche Vorschlag zuerst in der Liste steht.
        var nummer = VonHand();
        ids = await EingangAsync(a.Id, new EingangNeu(a.Pos, nummer, true), new(a.Pos, nummer));
        Assert.Equal(nummer, (await SatzAsync(ids[1])).Nummer);
    }

    [Fact]
    public async Task Code_findet_Kennung_und_Nummer_in_jeder_Schreibweise()
    {
        var a = await AuftragAsync();
        var satz = await SatzAsync((await EingangAsync(a.Id, new EingangNeu(a.Pos)))[0]);
        foreach (var code in new[] { satz.Kennung, $" {satz.Kennung.ToLowerInvariant()} ", satz.Nummer })
            Assert.Equal(satz.Id, (await _http.GetFromJsonAsync<LebenslaufDto>($"{Pfad}/code/{Uri.EscapeDataString(code)}"))!.Id);
        await AbgelehntAsync(await _http.GetAsync($"{Pfad}/code/XX-1"), "keinen Lebenslauf");
    }

    [Fact]
    public async Task Bekannte_Komponente_erhaelt_nur_einen_neuen_Eingang()
    {
        var (alt, ids) = await VersendetAsync();
        var vorher = await SatzAsync(ids[0]);
        Assert.Null(vorher.AuftragId);
        Assert.NotNull(vorher.LetzterVersand);
        var neu = await AuftragAsync(kunde: alt.Kunde);
        Assert.Empty(await BekanntAsync(neu.Id, new EingangBekannt(ids[0], neu.Pos)));
        var nachher = await SatzAsync(ids[0]);
        Assert.Equal((vorher.Nummer, vorher.Kennung, neu.Id), (nachher.Nummer, nachher.Kennung, nachher.AuftragId));
        Assert.Equal([(Vorgangsart.Eingang, neu.Id), (Vorgangsart.Versand, alt.Id), (Vorgangsart.Eingang, alt.Id)], (await VorgaengeAsync(ids[0])).Select(v => (v.Art, v.AuftragId!.Value)));
        Assert.Equal(AuftragStatus.InArbeit, (await AuftragSatzAsync(neu.Id)).Status);
    }

    [Fact]
    public async Task Bekannte_Komponente_wird_abgelehnt()
    {
        var kuerzel = Kuerzel();
        var haupt = await KundeAsync(kuerzel);
        var a = await AuftragAsync(kunde: haupt);
        var id = (await EingangAsync(a.Id, new EingangNeu(a.Pos)))[0];
        var werk = await AuftragAsync(kunde: await NeuAsync("/api/kunden", new KundeEingabe("Werk", new(), haupt)));
        await AbgelehntAsync(await BekanntSendenAsync(werk.Id, new EingangBekannt(id, werk.Pos)), "ist noch bei uns");
        await AbgelehntAsync(await BekanntSendenAsync(werk.Id, new EingangBekannt(id, werk.Pos)), (await AuftragSatzAsync(a.Id)).Nummer.ToString());
        await StatusAsync(a, AuftragStatus.Versendet);
        await AbgelehntAsync(await BekanntSendenAsync(werk.Id, new EingangBekannt(id, werk.Pos), new(id, werk.Pos)), "mehrfach");
        await AbgelehntAsync(await BekanntSendenAsync(werk.Id, new EingangBekannt(999999, werk.Pos)), "nicht vorhanden");
        await BekanntAsync(werk.Id, new EingangBekannt(id, werk.Pos));
    }

    [Fact]
    public async Task Bekannte_Komponente_kann_ueber_einen_anderen_Kunden_kommen()
    {
        var (_, ids) = await VersendetAsync();
        var vorher = await SatzAsync(ids[0]);
        var fremd = await AuftragAsync();
        await BekanntAsync(fremd.Id, new EingangBekannt(ids[0], fremd.Pos));
        var nachher = await SatzAsync(ids[0]);
        // Die Kennung auf dem Etikett und ihr Kunde bleiben.
        Assert.Equal((vorher.Kennung, vorher.KundeId, fremd.Id), (nachher.Kennung, nachher.KundeId, nachher.AuftragId));
    }

    [Fact]
    public async Task Garantie_erhaelt_je_Komponente_eine_eigene_Position()
    {
        var (alt, ids) = await VersendetAsync(2);
        var neu = await AuftragAsync(kunde: alt.Kunde);
        await BekanntAsync(neu.Id, [.. ids.Select(id => new EingangBekannt(id, neu.Pos, Garantie.Ja))]);
        var positionen = (await AuftragDetailAsync(neu.Id)).Positionen;
        Assert.Equal([(neu.Leistung, 4m, 195m, 0), (neu.Leistung, 1m, 0m, 1), (neu.Leistung, 1m, 0m, 1)], positionen.Select(p => (p.LeistungId, p.Menge, p.Preis, p.Eingegangen)));
        Assert.All(ids, id => Assert.Equal(Garantie.Ja, VorgaengeAsync(id).Result[0].Garantie));
    }

    [Fact]
    public async Task Zurueckgenommener_Garantie_Eingang_entfernt_seine_Position()
    {
        var (alt, ids) = await VersendetAsync(2);
        var neu = await AuftragAsync(kunde: alt.Kunde);
        await BekanntAsync(neu.Id, [.. ids.Select(id => new EingangBekannt(id, neu.Pos, Garantie.Ja))]);
        async Task ZurueckAsync(int id) =>
            Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(id, (await VorgaengeAsync(id))[0].Id)).StatusCode);
        await ZurueckAsync(ids[0]);
        var positionen = (await AuftragDetailAsync(neu.Id)).Positionen;
        Assert.Equal([0, 1], positionen.Select(p => p.Eingegangen));
        // Mit eigenem Preis ist es keine reine Garantie-Position mehr und bleibt stehen.
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/auftraege/{neu.Id}/positionen/{positionen[1].Id}", new AuftragPosEingabe(neu.Leistung, 1, 50))).StatusCode);
        await ZurueckAsync(ids[1]);
        Assert.Equal(2, (await AuftragDetailAsync(neu.Id)).Positionen.Count);
    }

    [Fact]
    public async Task Offene_Garantie_wird_spaeter_entschieden()
    {
        var (alt, ids) = await VersendetAsync();
        var neu = await AuftragAsync(kunde: alt.Kunde);
        await BekanntAsync(neu.Id, new EingangBekannt(ids[0], neu.Pos, Garantie.Offen));
        Assert.Single((await AuftragDetailAsync(neu.Id)).Positionen);
        var vorgaenge = await VorgaengeAsync(ids[0]);
        var eingang = vorgaenge[0].Id;
        await StatusAsync(neu, AuftragStatus.Abgerechnet);
        await AbgelehntAsync(await VorgangAendernAsync(ids[0], eingang, new(null, Garantie.Ja)), "abgeschlossen");
        await StatusAsync(neu, AuftragStatus.InArbeit);
        Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(ids[0], (await VorgaengeAsync(ids[0]))[0].Id)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await VorgangAendernAsync(ids[0], eingang, new(" geht nicht an ", Garantie.Ja))).StatusCode);
        Assert.Equal([0, 1], (await AuftragDetailAsync(neu.Id)).Positionen.Select(p => p.Eingegangen));
        Assert.Equal(("geht nicht an", Garantie.Ja), (await VorgaengeAsync(ids[0]))[0] is var v ? (v.Fehlerbeschreibung, v.Garantie) : default);
        await AbgelehntAsync(await VorgangAendernAsync(ids[0], eingang, new(null, Garantie.Nein)), "zurücknehmen");
        Assert.Equal(HttpStatusCode.NoContent, (await VorgangAendernAsync(ids[0], eingang, new("LED aus", Garantie.Ja))).StatusCode);
        Assert.Equal(2, (await AuftragDetailAsync(neu.Id)).Positionen.Count);
        // Der Versand läuft über die Garantie-Position.
        await StatusAsync(neu, AuftragStatus.Versendet);
        Assert.Equal(HttpStatusCode.NotFound, (await VorgangAendernAsync(ids[0], 999999, new())).StatusCode);
        // Nur ein Eingang hat Angaben des Kunden.
        await AbgelehntAsync(await VorgangAendernAsync(ids[0], (await VorgaengeAsync(ids[0]))[0].Id, new("x")), "Eingang");
    }

    [Theory]
    [InlineData(AuftragStatus.Versendet)]
    [InlineData(AuftragStatus.Abgerechnet)]
    public async Task Versendet_und_abgerechnet_buchen_den_Versand(AuftragStatus status)
    {
        var a = await AuftragAsync();
        var ids = await EingangAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos));
        Assert.Equal(2, (await AuftragDetailAsync(a.Id)).BeiUns);
        await AbgelehntAsync(await _http.PutAsJsonAsync($"/api/auftraege/{a.Id}", new AuftragEingabe(a.Kunde, status)), "Benutzer");
        Assert.Equal(AuftragStatus.InArbeit, (await AuftragSatzAsync(a.Id)).Status);
        await StatusAsync(a, status);
        await StatusAsync(a, status);
        foreach (var id in ids)
        {
            var vorgaenge = await VorgaengeAsync(id);
            Assert.Equal([(Vorgangsart.Versand, "versender", a.Id), (Vorgangsart.Eingang, "test", a.Id)], vorgaenge.Select(v => (v.Art, v.Benutzer, v.AuftragId!.Value)));
            Assert.Null((await SatzAsync(id)).AuftragId);
        }
        Assert.Equal(0, (await AuftragDetailAsync(a.Id)).BeiUns);
    }

    [Fact]
    public async Task Stornieren_verlangt_dass_nichts_mehr_bei_uns_ist()
    {
        var a = await AuftragAsync();
        await EingangAsync(a.Id, new EingangNeu(a.Pos));
        await AbgelehntAsync(await StatusSendenAsync(a, AuftragStatus.Storniert), "noch bei uns");
        await StatusAsync(a, AuftragStatus.Versendet);
        await StatusAsync(a, AuftragStatus.Storniert);
    }

    [Fact]
    public async Task Eingang_nach_Versand_setzt_den_Auftrag_wieder_in_Arbeit()
    {
        var (a, _) = await VersendetAsync();
        await EingangAsync(a.Id, new EingangNeu(a.Pos));
        Assert.Equal(AuftragStatus.InArbeit, (await AuftragSatzAsync(a.Id)).Status);
    }

    [Fact]
    public async Task Gesamtstatus_ergibt_sich_nur_aus_einer_Pruefung()
    {
        var a = await AuftragAsync();
        var id = (await EingangAsync(a.Id, new EingangNeu(a.Pos)))[0];
        async Task<Pruefstatus?> DanachAsync(Vorgangsart art, Pruefstatus? status = null)
        {
            await fixture.SpeichernAsync(new LblVorgang { KomponenteId = id, Vorgangsart = art, Pruefstatus = status, Zeitpunkt = DateTime.UtcNow, Benutzer = "test" });
            return (await SatzAsync(id)).Gesamtstatus;
        }
        Assert.Null((await SatzAsync(id)).Gesamtstatus);
        Assert.Equal(Pruefstatus.Nio, await DanachAsync(Vorgangsart.Pruefung, Pruefstatus.Nio));
        // Nach einer Reparatur steht das Ergebnis erst mit der nächsten Prüfung fest.
        Assert.Null(await DanachAsync(Vorgangsart.Reparatur));
        Assert.Equal(Pruefstatus.Io, await DanachAsync(Vorgangsart.Pruefung, Pruefstatus.Io));
        // Der Versand ändert nichts daran, der nächste Eingang schon.
        await StatusAsync(a, AuftragStatus.Versendet);
        Assert.Equal(Pruefstatus.Io, (await SatzAsync(id)).Gesamtstatus);
        var neu = await AuftragAsync(kunde: a.Kunde);
        await BekanntAsync(neu.Id, new EingangBekannt(id, neu.Pos));
        Assert.Null((await SatzAsync(id)).Gesamtstatus);

        // Eine Prüfung hat immer ein Ergebnis, alle anderen Vorgänge nie.
        await Assert.ThrowsAsync<DbUpdateException>(() => DanachAsync(Vorgangsart.Pruefung));
        await Assert.ThrowsAsync<DbUpdateException>(() => DanachAsync(Vorgangsart.Reparatur, Pruefstatus.Io));
    }

    [Fact]
    public async Task Hinweis_aendert_weder_Status_noch_Aufenthalt()
    {
        var a = await AuftragAsync();
        var id = (await EingangAsync(a.Id, new EingangNeu(a.Pos)))[0];
        Task<HttpResponseMessage> Senden(int komponente, string text, string benutzer = "td") => _http.PostAsJsonAsync($"{Pfad}/{komponente}/hinweise", new HinweisEingabe(text, benutzer));
        await AbgelehntAsync(await Senden(id, " "), "Hinweis");
        await AbgelehntAsync(await Senden(id, "x", ""), "Benutzer");
        Assert.Equal(HttpStatusCode.NotFound, (await Senden(999999, "x")).StatusCode);

        await fixture.SpeichernAsync(new LblVorgang { KomponenteId = id, Vorgangsart = Vorgangsart.Pruefung, Pruefstatus = Pruefstatus.Io, Zeitpunkt = DateTime.UtcNow, Benutzer = "test" });
        var neu = await NeuAsync($"{Pfad}/{id}/hinweise", new HinweisEingabe(" Gehäuse\r\nverkratzt ", " td "));
        var hinweis = (await VorgaengeAsync(id))[0];
        Assert.Equal((neu, Vorgangsart.Hinweis, "Gehäuse\nverkratzt", "td", (int?)null), (hinweis.Id, hinweis.Art, hinweis.Beschreibung, hinweis.Benutzer, hinweis.AuftragId));
        Assert.Equal((Pruefstatus.Io, a.Id), ((await SatzAsync(id)).Gesamtstatus, (await SatzAsync(id)).AuftragId));
        // Nach dem Zurücknehmen ist die Komponente weiterhin bei uns.
        Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(id, neu)).StatusCode);
        Assert.Equal(a.Id, (await SatzAsync(id)).AuftragId);

        // Auch nach dem Versand und bei abgeschlossenem Auftrag.
        await StatusAsync(a, AuftragStatus.Abgerechnet);
        neu = await NeuAsync($"{Pfad}/{id}/hinweise", new HinweisEingabe("Kunde angerufen", "td"));
        Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(id, neu)).StatusCode);
        Assert.Null((await SatzAsync(id)).AuftragId);
    }

    [Fact]
    public async Task Letzter_Vorgang_laesst_sich_zuruecknehmen()
    {
        var (a, ids) = await VersendetAsync();
        var id = ids[0];
        var vorgaenge = await VorgaengeAsync(id);
        await AbgelehntAsync(await ZuruecknehmenAsync(id, vorgaenge[1].Id), "letzte Vorgang");
        Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(id, vorgaenge[0].Id)).StatusCode);
        Assert.Equal(a.Id, (await SatzAsync(id)).AuftragId);

        var upload = await _http.PostAsync($"{Pfad}/{id}/vorgaenge/{vorgaenge[1].Id}/dokumente?art=Pdf&name=Protokoll", new ByteArrayContent([.. "%PDF-1.7"u8]));
        var dokument = (await upload.Content.ReadFromJsonAsync<NeueId>())!.Id;
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync($"/api/dokumente/{dokument}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ZuruecknehmenAsync(id, vorgaenge[1].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"{Pfad}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/dokumente/{dokument}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ZuruecknehmenAsync(id, vorgaenge[1].Id)).StatusCode);
        // Ohne Eingang ist die Position wieder frei.
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/auftraege/{a.Id}/positionen/{a.Pos}")).StatusCode);
    }

    [Fact]
    public async Task Ruecknahme_bei_abgeschlossenem_Auftrag_wird_abgelehnt()
    {
        var (a, ids) = await VersendetAsync();
        await StatusAsync(a, AuftragStatus.Abgerechnet);
        await AbgelehntAsync(await ZuruecknehmenAsync(ids[0], (await VorgaengeAsync(ids[0]))[0].Id), "abgeschlossen");
    }

    [Fact]
    public async Task Position_mit_Eingang_ist_gesperrt()
    {
        var a = await AuftragAsync();
        await EingangAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos));
        var pfad = $"/api/auftraege/{a.Id}/positionen/{a.Pos}";
        await AbgelehntAsync(await _http.DeleteAsync(pfad), "Eingang");
        await AbgelehntAsync(await _http.PutAsJsonAsync(pfad, new AuftragPosEingabe(await LeistungAsync(), 4)), "Eingang");
        await AbgelehntAsync(await _http.PutAsJsonAsync($"/api/auftraege/{a.Id}", new AuftragEingabe(await KundeAsync(Kuerzel()), AuftragStatus.InArbeit)), "Eingang");
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync(pfad, new AuftragPosEingabe(a.Leistung, 5, 200))).StatusCode);
        var pos = Assert.Single((await AuftragDetailAsync(a.Id)).Positionen);
        Assert.Equal((5m, 200m, 2), (pos.Menge, pos.Preis, pos.Eingegangen));
    }

    [Fact]
    public async Task Lebenslauf_pflegen_und_Bild_anhaengen()
    {
        var a = await AuftragAsync();
        var ids = await EingangAsync(a.Id, new EingangNeu(a.Pos), new(a.Pos));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"{Pfad}/{ids[0]}", new LebenslaufEingabe(" SN 1 ", true))).StatusCode);
        var satz = await SatzAsync(ids[0]);
        Assert.Equal(("SN 1", true), (satz.Seriennummer, satz.KlaerungKz));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/999999", new LebenslaufEingabe())).StatusCode);

        var vorgang = (await VorgaengeAsync(ids[0]))[0].Id;
        Task<HttpResponseMessage> Hochladen(int id) =>
            _http.PostAsync($"{Pfad}/{id}/vorgaenge/{vorgang}/dokumente?art=Bild&name=Platine", new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal(HttpStatusCode.Created, (await Hochladen(ids[0])).StatusCode);
        Assert.Equal(("Platine", DokumentArt.Bild), Assert.Single((await VorgaengeAsync(ids[0]))[0].Dokumente) is var d ? (d.Name, d.Art) : default);
        Assert.Equal(HttpStatusCode.NotFound, (await Hochladen(ids[1])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await VorgangAendernAsync(ids[1], vorgang, new("x"))).StatusCode);
    }
}
