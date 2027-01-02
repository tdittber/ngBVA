using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ngBVA.Daten;
using Testcontainers.PostgreSql;

namespace ngBVA.Service.Tests;

public class ServiceFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private WebApplicationFactory<Program> _factory = null!;
    public HttpClient Http { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Ngbva", _container.GetConnectionString())
                .UseSetting("Dokumente:Pfad", Path.Combine(Path.GetTempPath(), "ngbva-tests")));
        Http = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Für Daten, die sich über den Service noch nicht anlegen lassen.</summary>
    public async Task SpeichernAsync(object satz)
    {
        await using var bereich = _factory.Services.CreateAsyncScope();
        var db = bereich.ServiceProvider.GetRequiredService<BvaDbContext>();
        db.Add(satz);
        await db.SaveChangesAsync();
    }

    public Task<McpClient> McpAsync() => McpClient.CreateAsync(new HttpClientTransport(
        new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
        _factory.CreateClient()));
}

public class ServiceTests(ServiceFixture fixture) : IClassFixture<ServiceFixture>
{
    private readonly HttpClient _http = fixture.Http;

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";

    private async Task<int> NeuAsync(string pfad, object eingabe)
    {
        var antwort = await _http.PostAsJsonAsync(pfad, eingabe);
        Assert.True(antwort.StatusCode == HttpStatusCode.Created, $"{pfad}: {antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
        return (await antwort.Content.ReadFromJsonAsync<NeueId>())!.Id;
    }

    private async Task<JsonNode> HolenAsync(string pfad)
    {
        var antwort = await _http.GetAsync(pfad);
        Assert.True(antwort.IsSuccessStatusCode, $"{pfad}: {antwort.StatusCode}");
        return (await antwort.Content.ReadFromJsonAsync<JsonNode>())!;
    }

    private async Task<int[]> SuchenAsync(object suche)
    {
        var antwort = await _http.PostAsJsonAsync("/api/teile/suche", suche);
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        return [.. (await antwort.Content.ReadFromJsonAsync<JsonNode>())!["zeilen"]!.AsArray().Select(z => (int)z!["id"]!)];
    }

    private Task<int> FamilieAsync(int? parent = null) => NeuAsync("/api/familien", new FamilieEingabe(Name("Familie"), parent));
    private async Task<int> TeilAsync(int? familie = null, decimal min = 0) =>
        await NeuAsync("/api/teile", new TeilEingabe(Name("Teil"), familie ?? await FamilieAsync(), MinBestand: min));
    private Task<int> LagerortAsync() => NeuAsync("/api/lagerorte", new StammEingabe(Name("Ort")));
    private Task<int> ZugangAsync(int teil, int ort, decimal menge) =>
        NeuAsync("/api/buchungen", new BuchungEingabe(teil, ort, Buchungsart.Zugang, menge, "test"));

    [Fact]
    public async Task Health_meldet_ok() =>
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/health")).StatusCode);

    [Fact]
    public async Task OpenApi_beschreibt_die_Schnittstelle() =>
        Assert.NotNull((await HolenAsync("/openapi/v1.json"))["paths"]!["/api/teile/{id}"]);

    [Fact]
    public async Task Suche_findet_Teile_ueber_Text_und_uebergeordnete_Familie()
    {
        var oben = await FamilieAsync();
        var teil = await TeilAsync(await FamilieAsync(oben));
        await TeilAsync();
        var name = (string)(await HolenAsync($"/api/teile/{teil}"))["teil"]!["bezeichnung"]!;

        Assert.Equal([teil], await SuchenAsync(new { familieId = oben }));
        Assert.Equal([teil], await SuchenAsync(new { text = name.ToUpperInvariant() }));
        Assert.Empty(await SuchenAsync(new { text = "%", familieId = oben }));
    }

    [Fact]
    public async Task Suche_sortiert_nach_jeder_Spalte_mit_leeren_Werten_am_Ende()
    {
        var familie = await FamilieAsync();
        var praefix = Name("Sort");
        Task<int> Teil(string name, string? beschreibung, decimal min, decimal max) =>
            NeuAsync("/api/teile", new TeilEingabe($"{praefix}-{name}", familie, beschreibung, min, max));
        var (a, b, c) = (await Teil("a", "y", 5, 1), await Teil("b", null, 0, 3), await Teil("c", "x", 1, 2));
        var (ort1, ort2) = (await NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-1")), await NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-2")));
        await ZugangAsync(a, ort2, 2);
        await ZugangAsync(c, ort1, 9);

        async Task Erwartet(TeilSpalte spalte, int[] auf, int[] ab)
        {
            Assert.Equal(auf, await SuchenAsync(new { familieId = familie, sortierung = spalte }));
            Assert.Equal(ab, await SuchenAsync(new { familieId = familie, sortierung = spalte, absteigend = true }));
        }
        await Erwartet(TeilSpalte.Bezeichnung, [a, b, c], [c, b, a]);
        await Erwartet(TeilSpalte.Beschreibung, [c, a, b], [a, c, b]);
        await Erwartet(TeilSpalte.Familie, [a, b, c], [a, b, c]);
        await Erwartet(TeilSpalte.Bestand, [b, a, c], [c, a, b]);
        await Erwartet(TeilSpalte.MinBestand, [b, c, a], [a, c, b]);
        await Erwartet(TeilSpalte.MaxBestand, [a, c, b], [b, c, a]);
        await Erwartet(TeilSpalte.Mangel, [b, c, a], [a, b, c]);
        await Erwartet(TeilSpalte.LetzteBuchung, [a, c, b], [c, a, b]);
        await Erwartet(TeilSpalte.LetzterLagerort, [c, a, b], [a, c, b]);

        var zeile = (await HolenAsync($"/api/teile/{a}"))["teil"]!;
        Assert.Equal($"{praefix}-2", (string)zeile["letzterLagerort"]!);
        Assert.Equal("Zugang", (string)zeile["letzteBuchungsart"]!);
        var orte = (await HolenAsync($"/api/lagerorte?suche={praefix}")).AsArray();
        Assert.Equal([$"{praefix}-c", $"{praefix}-a"], orte.Select(o => (string)o!["letztesTeil"]!));
        Assert.Equal((DateTime)zeile["letzteBuchungAm"]!, (DateTime)orte[1]!["letzteBuchungAm"]!);
    }

    [Fact]
    public async Task Merkmale_eines_Teils_stehen_in_der_Reihenfolge_der_Familie()
    {
        var (familie, andere) = (await FamilieAsync(), await FamilieAsync());
        var m = new int[3];
        for (var i = 0; i < 3; i++)
            m[i] = await NeuAsync("/api/merkmale", new MerkmalNeu(Name("M" + i), MerkmalTyp.Variabel));
        async Task Zuordnen(int f, params int[] ids) => Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/familien/{f}/merkmale", ids)).StatusCode);
        var teil = await TeilAsync(familie);
        async Task Erwartet(params int[] ids) =>
            Assert.Equal(ids, (await HolenAsync($"/api/teile/{teil}"))["merkmale"]!.AsArray().Select(x => (int)x!["merkmalId"]!));

        await Zuordnen(familie, m[2], m[0], m[1]);
        foreach (var id in m)
            await _http.PutAsJsonAsync($"/api/teile/{teil}/merkmale/{id}", new MerkmalwertEingabe(Zahl: 1));
        await Erwartet(m[2], m[0], m[1]);
        await Zuordnen(familie, m[1], m[2]);
        await Erwartet(m[1], m[2], m[0]);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/familien/{andere}/merkmale", new[] { 999999 })).StatusCode);
    }

    [Fact]
    public async Task Suche_filtert_nach_Merkmalen()
    {
        var familie = await FamilieAsync();
        var katalog = await NeuAsync("/api/kataloge", new StammEingabe(Name("Katalog")));
        var radial = await NeuAsync($"/api/kataloge/{katalog}/werte", new KatalogwertEingabe("radial"));
        var kapazitaet = await NeuAsync("/api/merkmale", new MerkmalNeu(Name("Kap"), MerkmalTyp.Variabel));
        var bauform = await NeuAsync("/api/merkmale", new MerkmalNeu(Name("Bauform"), MerkmalTyp.Attributiv, KatalogId: katalog));
        foreach (var m in new[] { kapazitaet, bauform })
            Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsync($"/api/familien/{familie}/merkmale/{m}", null)).StatusCode);
        var (klein, gross) = (await TeilAsync(familie), await TeilAsync(familie));
        async Task Setzen(int teil, int merkmal, MerkmalwertEingabe wert) => Assert.Equal(HttpStatusCode.NoContent,
            (await _http.PutAsJsonAsync($"/api/teile/{teil}/merkmale/{merkmal}", wert)).StatusCode);
        await Setzen(klein, kapazitaet, new(Zahl: 100));
        await Setzen(gross, kapazitaet, new(Zahl: 470));
        await Setzen(gross, bauform, new(MerkmalWertId: radial));

        Assert.Equal([klein], await SuchenAsync(new { familieId = familie, merkmale = new[] { new { merkmalId = kapazitaet, von = 50, bis = 200 } } }));
        Assert.Equal([gross], await SuchenAsync(new { merkmale = new[] { new { merkmalId = bauform, merkmalWertIds = new[] { radial } } } }));
        Assert.Equal(2, (await HolenAsync($"/api/familien/{familie}/merkmale")).AsArray().Count);
        Assert.Empty((await HolenAsync($"/api/familien/{await FamilieAsync(familie)}/merkmale?nurEigene=true")).AsArray());
        Assert.Equal(2, (await HolenAsync($"/api/teile/{gross}"))["merkmale"]!.AsArray().Count);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/teile/{gross}/merkmale/{bauform}")).StatusCode);
        Assert.Single((await HolenAsync($"/api/teile/{gross}"))["merkmale"]!.AsArray());
    }

    [Fact]
    public async Task Einheiten_werden_bei_der_Suche_umgerechnet()
    {
        var katalog = await NeuAsync("/api/einheitkataloge", new StammEingabe(Name("Kapazität")));
        var nano = await NeuAsync($"/api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("nF", 0.000000001m));
        var mikro = await NeuAsync($"/api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("µF", 0.000001m));
        var unbenutzt = await NeuAsync($"/api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("F", 1));
        var merkmal = await NeuAsync("/api/merkmale", new MerkmalNeu(Name("Kap"), MerkmalTyp.Variabel, katalog));
        var familie = await FamilieAsync();
        await _http.PutAsync($"/api/familien/{familie}/merkmale/{merkmal}", null);
        var (a, b) = (await TeilAsync(familie), await TeilAsync(familie));
        await _http.PutAsJsonAsync($"/api/teile/{a}/merkmale/{merkmal}", new MerkmalwertEingabe(Zahl: 1000, EinheitId: nano));
        await _http.PutAsJsonAsync($"/api/teile/{b}/merkmale/{merkmal}", new MerkmalwertEingabe(Zahl: 47, EinheitId: mikro));
        object Filter(decimal von, decimal bis, int? einheit) => new { merkmale = new[] { new { merkmalId = merkmal, von, bis, einheitId = einheit } } };

        Assert.Equal([a], await SuchenAsync(Filter(1, 10, mikro)));
        Assert.Equal([b], await SuchenAsync(Filter(40000, 50000, nano)));
        Assert.Equal([a], await SuchenAsync(Filter(0.0000005m, 0.00001m, null)));
        Assert.Equal("nF", (string)(await HolenAsync($"/api/teile/{a}"))["merkmale"]![0]!["einheit"]!);

        Assert.Equal(["nF", "µF", "F"], (await HolenAsync($"/api/einheitkataloge/{katalog}/einheiten")).AsArray().Select(e => (string)e!["bezeichnung"]!));
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync($"/api/einheitkataloge/{katalog}/einheiten/{nano}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/einheitkataloge/{katalog}/einheiten/{unbenutzt}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync($"/api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("mF", 0))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/merkmale/{merkmal}", new MerkmalAenderung(Name("Kap")))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/merkmale/{merkmal}", new MerkmalAenderung(Name("Kap"), katalog))).StatusCode);
    }

    [Fact]
    public async Task Standardeinheit_muss_aus_dem_Einheiten_Katalog_des_Merkmals_stammen()
    {
        async Task<(int Katalog, int Einheit)> KatalogAsync()
        {
            var id = await NeuAsync("/api/einheitkataloge", new StammEingabe(Name("Kapazität")));
            return (id, await NeuAsync($"/api/einheitkataloge/{id}/einheiten", new EinheitEingabe("µF", 0.000001m)));
        }
        var (eigen, fremd) = (await KatalogAsync(), await KatalogAsync());
        var name = Name("Kap");
        var id = await NeuAsync("/api/merkmale", new MerkmalNeu(name, MerkmalTyp.Variabel, eigen.Katalog, StandardEinheitId: eigen.Einheit));
        async Task<int?> StandardAsync() => (int?)(await HolenAsync("/api/merkmale")).AsArray().Single(m => (int)m!["id"]! == id)!["standardEinheitId"];
        Assert.Equal(eigen.Einheit, await StandardAsync());

        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync("/api/merkmale", new MerkmalNeu(Name("Kap"), MerkmalTyp.Variabel, eigen.Katalog, StandardEinheitId: fremd.Einheit))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/merkmale/{id}", new MerkmalAenderung(name, eigen.Katalog, StandardEinheitId: fremd.Einheit))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync($"/api/einheitkataloge/{eigen.Katalog}/einheiten/{eigen.Einheit}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/merkmale/{id}", new MerkmalAenderung(name, eigen.Katalog))).StatusCode);
        Assert.Null(await StandardAsync());
    }

    [Fact]
    public async Task Suche_zeigt_Bestand_und_Mangel()
    {
        var familie = await FamilieAsync();
        var teil = await TeilAsync(familie, min: 10);
        await ZugangAsync(teil, await LagerortAsync(), 4);
        var antwort = await _http.PostAsJsonAsync("/api/teile/suche", new { familieId = familie });
        var zeile = (await antwort.Content.ReadFromJsonAsync<JsonNode>())!["zeilen"]![0]!;
        Assert.Equal(4m, (decimal)zeile["bestand"]!);
        Assert.True((bool)zeile["mangel"]!);
    }

    [Fact]
    public async Task Buchen_und_umbuchen_ohne_Loeschen()
    {
        var (teil, a, b) = (await TeilAsync(), await LagerortAsync(), await LagerortAsync());
        var buchung = await ZugangAsync(teil, a, 5);

        var zuViel = await _http.PostAsJsonAsync("/api/buchungen", new BuchungEingabe(teil, a, Buchungsart.Abgang, 6, "test"));
        Assert.Equal(HttpStatusCode.Conflict, zuViel.StatusCode);
        Assert.Contains("reicht nicht", (string)(await zuViel.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.PostAsJsonAsync("/api/buchungen/umbuchung", new UmbuchungEingabe(teil, a, b, 2, "test"))).StatusCode);
        Assert.Equal(3, (await HolenAsync($"/api/buchungen?teilId={teil}")).AsArray().Count);
        Assert.Equal(2, (await HolenAsync($"/api/teile/{teil}"))["bestaende"]!.AsArray().Count);

        Assert.False((await _http.DeleteAsync($"/api/buchungen/{buchung}")).IsSuccessStatusCode);
        Assert.Equal(3, (await HolenAsync($"/api/buchungen?teilId={teil}")).AsArray().Count);
        Assert.DoesNotContain("/api/buchungen/{id}", (await HolenAsync("/openapi/v1.json"))["paths"]!.AsObject().Select(p => p.Key));
    }

    [Fact]
    public async Task Buchungen_suchen_sortieren_und_blaettern()
    {
        var praefix = Name("Hist");
        var familie = await FamilieAsync();
        var (a, b) = (await NeuAsync("/api/teile", new TeilEingabe($"{praefix}-a", familie)), await NeuAsync("/api/teile", new TeilEingabe($"{praefix}-b", familie)));
        var (ort1, ort2) = (await NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-1")), await NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-2")));
        Task<int> Buchen(int teil, int ort, Buchungsart art, decimal menge, string benutzer, string? bemerkung = null) =>
            NeuAsync("/api/buchungen", new BuchungEingabe(teil, ort, art, menge, benutzer, bemerkung));
        var x = await Buchen(a, ort2, Buchungsart.Zugang, 5, "Zoe", "100%");
        var y = await Buchen(b, ort1, Buchungsart.Zugang, 9, "Anna");
        var z = await Buchen(a, ort2, Buchungsart.Abgang, 2, "Mia", "defekt");

        async Task<BuchungenSeite> Suchen(object suche)
        {
            var antwort = await _http.PostAsJsonAsync("/api/buchungen/suche", suche);
            Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
            return (await antwort.Content.ReadFromJsonAsync<BuchungenSeite>())!;
        }
        async Task Erwartet(object suche, params int[] ids) => Assert.Equal(ids, (await Suchen(suche)).Zeilen.Select(t => t.Id));

        await Erwartet(new { text = praefix }, z, y, x);
        await Erwartet(new { text = $"{praefix}-1".ToUpperInvariant() }, y);
        await Erwartet(new { teilId = a }, z, x);
        await Erwartet(new { teilId = a, text = "%" }, x);
        await Erwartet(new { teilId = a, text = "DEFEKT" }, z);
        await Erwartet(new { teilId = a, buchungsart = "Zugang" }, x);

        async Task Sortiert(BuchungSpalte spalte, int[] auf, int[] ab)
        {
            await Erwartet(new { text = praefix, sortierung = spalte, absteigend = false }, auf);
            await Erwartet(new { text = praefix, sortierung = spalte, absteigend = true }, ab);
        }
        await Sortiert(BuchungSpalte.Zeitpunkt, [x, y, z], [z, y, x]);
        await Sortiert(BuchungSpalte.Teil, [z, x, y], [y, z, x]);
        await Sortiert(BuchungSpalte.Lagerort, [y, z, x], [z, x, y]);
        await Sortiert(BuchungSpalte.Buchungsart, [z, y, x], [y, x, z]);
        await Sortiert(BuchungSpalte.Menge, [z, x, y], [y, x, z]);
        await Sortiert(BuchungSpalte.Benutzer, [y, z, x], [x, z, y]);
        await Sortiert(BuchungSpalte.Bemerkung, [x, z, y], [z, x, y]);

        var seite = await Suchen(new { text = praefix, seite = 2, seitenGroesse = 2 });
        Assert.Equal((3, x), (seite.Gesamt, seite.Zeilen.Single().Id));

        // Von zählt mit, Bis nicht mehr.
        var mitte = (await Suchen(new { teilId = b })).Zeilen[0].Zeitpunkt;
        await Erwartet(new { text = praefix, von = mitte }, z, y);
        await Erwartet(new { text = praefix, bis = mitte }, x);
        await Erwartet(new { text = praefix, von = new DateTimeOffset(mitte).ToOffset(TimeSpan.FromHours(2)) }, z, y);
    }

    [Fact]
    public async Task Doppelte_Bezeichnung_liefert_409()
    {
        var eingabe = new StammEingabe(Name("Ort"));
        await NeuAsync("/api/lagerorte", eingabe);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync("/api/lagerorte", eingabe)).StatusCode);
    }

    [Fact]
    public async Task Leere_Bezeichnung_liefert_409() =>
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync("/api/lagerorte", new StammEingabe(" "))).StatusCode);

    [Fact]
    public async Task Deaktivierter_Lagerort_erscheint_nur_auf_Wunsch()
    {
        var name = Name("Ort");
        var id = await NeuAsync("/api/lagerorte", new StammEingabe(name));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/lagerorte/{id}", new StammEingabe(name, false))).StatusCode);
        Assert.Empty((await HolenAsync($"/api/lagerorte?suche={name}")).AsArray());
        // Ohne Angabe bleibt das Kennzeichen unverändert.
        await _http.PutAsJsonAsync($"/api/lagerorte/{id}", new StammEingabe(name));
        Assert.Empty((await HolenAsync($"/api/lagerorte?suche={name}")).AsArray());
        Assert.Single((await HolenAsync($"/api/lagerorte?suche={name}&auchInaktive=true")).AsArray());
    }

    [Fact]
    public async Task Familie_kann_nicht_unter_sich_selbst_haengen()
    {
        var oben = await FamilieAsync();
        var unten = await FamilieAsync(oben);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/familien/{oben}", new FamilieEingabe(Name("F"), unten))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/familien/{oben}", new FamilieEingabe(Name("F"), oben))).StatusCode);
    }

    [Fact]
    public async Task Stueckliste_zeigt_fehlende_Teile()
    {
        var (genug, knapp, ort) = (await TeilAsync(), await TeilAsync(), await LagerortAsync());
        await ZugangAsync(genug, ort, 10);
        await ZugangAsync(knapp, ort, 3);
        var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL")));
        await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(genug, 2, "C1"));
        await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(knapp, 1, "C2"));
        var pos = await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(knapp, 1, "C3"));

        var zeilen = (await HolenAsync($"/api/stuecklisten/{liste}/verfuegbarkeit?anzahl=2")).AsArray();
        Assert.Equal(0m, (decimal)zeilen.Single(z => (int)z!["teilId"]! == genug)!["fehlt"]!);
        Assert.Equal(1m, (decimal)zeilen.Single(z => (int)z!["teilId"]! == knapp)!["fehlt"]!);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/stuecklisten/{liste}/positionen/{pos}")).StatusCode);
        Assert.Equal(2, (await HolenAsync($"/api/stuecklisten/{liste}/positionen")).AsArray().Count);
    }

    [Fact]
    public async Task Stueckliste_mit_Kategorie_und_Variante_ausbuchen()
    {
        var kategorie = await NeuAsync("/api/stuecklistenkategorien", new StuecklisteKategorieEingabe(Name("K")));
        var (teil, ort) = (await TeilAsync(), await LagerortAsync());
        await ZugangAsync(teil, ort, 5);
        var name = Name("SL");
        var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(name, KategorieId: kategorie));
        await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(teil, 1, "C1"));
        await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(teil, 2, "C2", "V 1"));
        async Task<JsonNode> Liste() => (await HolenAsync("/api/stuecklisten")).AsArray().Single(x => (int)x!["id"]! == liste)!;
        Assert.Equal(kategorie, (int)(await Liste())["kategorieId"]!);
        Assert.NotNull((await Liste())["geaendertAm"]);

        var bedarf = Assert.Single((await HolenAsync($"/api/stuecklisten/{liste}/verfuegbarkeit?variante=V%201")).AsArray())!;
        Assert.Equal((3m, 3m), ((decimal)bedarf["benoetigt"]!, (decimal)bedarf["lagerorte"]![0]!["vorschlag"]!));
        async Task<HttpStatusCode> Ausbuchen(decimal menge) => (await _http.PostAsJsonAsync($"/api/stuecklisten/{liste}/ausbuchung",
            new AusbuchungEingabe(1, "V 1", [new(teil, ort, menge)], "test"))).StatusCode;
        Assert.Equal(HttpStatusCode.Conflict, await Ausbuchen(2));
        Assert.Equal(HttpStatusCode.NoContent, await Ausbuchen(3));
        Assert.Equal(HttpStatusCode.Conflict, await Ausbuchen(3));
        Assert.Equal(2m, (decimal)(await HolenAsync($"/api/teile/{teil}"))["teil"]!["bestand"]!);

        await _http.PutAsJsonAsync($"/api/stuecklisten/{liste}", new StuecklisteEingabe(name));
        Assert.Null((await Liste())["kategorieId"]);
    }

    [Fact]
    public async Task Teil_zeigt_aktive_Stuecklisten_mit_Position()
    {
        var teil = await TeilAsync();
        var (aktiv, inaktiv) = (Name("SL"), Name("SL"));
        foreach (var name in new[] { aktiv, inaktiv })
        {
            var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(name));
            await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(teil, 2, "C1"));
            if (name == inaktiv)
                Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/stuecklisten/{liste}", new StuecklisteEingabe(name, AktivKz: false))).StatusCode);
        }
        var zeile = Assert.Single((await HolenAsync($"/api/teile/{teil}"))["stuecklisten"]!.AsArray())!;
        Assert.Equal((aktiv, 2m, "C1"), ((string)zeile["stueckliste"]!, (decimal)zeile["menge"]!, (string)zeile["position"]!));
    }

    [Fact]
    public async Task Leere_Lagerorte_sind_ohne_Buchung_oder_mit_Bestand_null()
    {
        var praefix = Name("Leer");
        Task<int> Ort(string name) => NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-{name}"));
        var (ohne, geleert, belegt) = (await Ort("1"), await Ort("2"), await Ort("3"));
        var (a, b) = (await TeilAsync(), await TeilAsync());
        await ZugangAsync(a, geleert, 4);
        await NeuAsync("/api/buchungen", new BuchungEingabe(a, geleert, Buchungsart.Abgang, 4, "test"));
        await ZugangAsync(a, belegt, 4);
        await NeuAsync("/api/buchungen", new BuchungEingabe(a, belegt, Buchungsart.Abgang, 4, "test"));
        await ZugangAsync(b, belegt, 1);

        async Task<int[]> Ids(string zusatz) => [.. (await HolenAsync($"/api/lagerorte?suche={praefix}{zusatz}")).AsArray().Select(l => (int)l!["id"]!)];
        Assert.Equal([ohne, geleert], await Ids("&nurLeere=true"));
        Assert.Equal([ohne, geleert, belegt], await Ids(""));
    }

    [Fact]
    public async Task Lagerort_zeigt_nur_Teile_mit_Bestand_an_diesem_Ort()
    {
        var praefix = Name("Belegt");
        Task<int> Ort(string name) => NeuAsync("/api/lagerorte", new StammEingabe($"{praefix}-{name}"));
        var (leer, einfach, mehrfach) = (await Ort("1"), await Ort("2"), await Ort("3"));
        var (a, b) = (await TeilAsync(), await TeilAsync());
        await ZugangAsync(a, einfach, 4);
        await ZugangAsync(a, einfach, 3);
        await ZugangAsync(b, einfach, 2);
        await NeuAsync("/api/buchungen", new BuchungEingabe(b, einfach, Buchungsart.Abgang, 2, "test"));
        await ZugangAsync(a, mehrfach, 1);
        await ZugangAsync(b, mehrfach, 5);

        Assert.Equal([0, 1, 2], (await HolenAsync($"/api/lagerorte?suche={praefix}")).AsArray().Select(l => (int)l!["teile"]!));

        async Task<(int, decimal)[]> Teile(int ort) =>
            [.. (await HolenAsync($"/api/lagerorte/{ort}/teile")).AsArray().Select(t => ((int)t!["teilId"]!, (decimal)t["menge"]!)).Order()];
        Assert.Empty(await Teile(leer));
        Assert.Equal([(a, 7m)], await Teile(einfach));
        Assert.Equal([(a, 1m), (b, 5m)], await Teile(mehrfach));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/lagerorte/999999/teile")).StatusCode);
    }

    [Fact]
    public async Task Bestelloption_kann_geaendert_werden()
    {
        var (teil, fremd) = (await TeilAsync(), await TeilAsync());
        var (alt, neu) = (await NeuAsync("/api/lieferanten", new LieferantEingabe(Name("L"))), await NeuAsync("/api/lieferanten", new LieferantEingabe(Name("L"))));
        var id = await NeuAsync($"/api/teile/{teil}/lieferanten", new LieferantTeilEingabe(alt, "A1", 1));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/teile/{teil}/lieferanten/{id}", new LieferantTeilEingabe(neu, "B2", 2.5m))).StatusCode);
        var zeile = Assert.Single((await HolenAsync($"/api/teile/{teil}"))["lieferanten"]!.AsArray())!;
        Assert.Equal((id, neu, "B2", 2.5m), ((int)zeile["id"]!, (int)zeile["lieferantId"]!, (string)zeile["artikelnummer"]!, (decimal)zeile["einzelpreis"]!));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"/api/teile/{fremd}/lieferanten/{id}", new LieferantTeilEingabe(neu, "B2", 3))).StatusCode);
    }

    [Fact]
    public async Task Position_einer_Stueckliste_kann_geaendert_werden()
    {
        var teil = await TeilAsync();
        var (liste, fremd) = (await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL"))), await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL"))));
        var pos = await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(teil, 1, "C1"));
        async Task<HttpStatusCode> Aendern(int stueckliste, decimal menge) =>
            (await _http.PutAsJsonAsync($"/api/stuecklisten/{stueckliste}/positionen/{pos}", new PositionEingabe(teil, menge, "C2"))).StatusCode;
        Assert.Equal(HttpStatusCode.NoContent, await Aendern(liste, 3));
        Assert.Equal(HttpStatusCode.Conflict, await Aendern(liste, 0));
        Assert.Equal(HttpStatusCode.NotFound, await Aendern(fremd, 4));
        var zeile = Assert.Single((await HolenAsync($"/api/teile/{teil}"))["stuecklisten"]!.AsArray())!;
        Assert.Equal((pos, 3m, "C2"), ((int)zeile["id"]!, (decimal)zeile["menge"]!, (string)zeile["position"]!));
    }

    [Fact]
    public async Task Dokumente_hochladen_abrufen_umbenennen_und_entfernen()
    {
        var teil = await TeilAsync();
        byte[] png = [0x89, .. "PNG-Testbild"u8], pdf = [.. "%PDF-1.7 Test"u8];
        Task<HttpResponseMessage> Hochladen(string art, string name, byte[] inhalt, int? id = null) =>
            _http.PostAsync($"/api/teile/{id ?? teil}/dokumente?art={art}&name={Uri.EscapeDataString(name)}", new ByteArrayContent(inhalt));

        var bild = (await (await Hochladen("Bild", "Vorderseite", png)).Content.ReadFromJsonAsync<NeueId>())!.Id;
        Assert.Equal(HttpStatusCode.Created, (await Hochladen("Pdf", "Datenblatt Ü", pdf)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Pdf", "falsch", png)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Bild", "falsch", pdf)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Bild", "falsch", [.. "<svg onload=x>"u8])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Bild", " ", png)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Bild", "ohne Teil", png, 999999)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Hochladen("Bild", "zu groß", [.. png, .. new byte[DokumentGrenzen.MaxBytes]])).StatusCode);

        var antwort = await _http.GetAsync($"/api/dokumente/{bild}");
        Assert.Equal("image/png", antwort.Content.Headers.ContentType!.MediaType);
        Assert.Equal(png, await antwort.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/dokumente/{bild}", new DokumentAenderung("Rückseite"))).StatusCode);
        async Task<string[]> Namen() => [.. (await HolenAsync($"/api/teile/{teil}"))["dokumente"]!.AsArray().Select(d => (string)d!["name"]!)];
        Assert.Equal(["Datenblatt Ü", "Rückseite"], (await Namen()).Order());
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/dokumente/{bild}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/dokumente/{bild}")).StatusCode);
        Assert.Equal(["Datenblatt Ü"], await Namen());
    }

    [Fact]
    public async Task Lieferant_wird_beim_Teil_mit_Preis_angezeigt()
    {
        var teil = await TeilAsync();
        var lieferant = await NeuAsync("/api/lieferanten", new LieferantEingabe(Name("SCHUKAT")));
        var artikel = await NeuAsync($"/api/teile/{teil}/lieferanten", new LieferantTeilEingabe(lieferant, "Y3754", 7.05m));
        Assert.Equal(7.05m, (decimal)(await HolenAsync($"/api/teile/{teil}"))["lieferanten"]![0]!["einzelpreis"]!);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/teile/{teil}/lieferanten/{artikel}")).StatusCode);
    }

    [Fact]
    public async Task Unbekanntes_Teil_liefert_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/teile/999999")).StatusCode);

    private static string Text(CallToolResult r) => string.Concat(r.Content.OfType<TextContentBlock>().Select(t => t.Text));

    [Fact]
    public async Task Mcp_bietet_die_Werkzeuge_an()
    {
        await using var mcp = await fixture.McpAsync();
        Assert.Equal(
            new[] { "buchen", "familien_auflisten", "lagerorte_suchen", "merkmale_der_familie", "stueckliste_verfuegbarkeit", "stuecklisten_auflisten", "teil_details", "teile_suchen", "umbuchen" },
            (await mcp.ListToolsAsync()).Select(t => t.Name).Order());
    }

    [Fact]
    public async Task Mcp_bucht_und_sucht_mit_denselben_Regeln()
    {
        var familie = await FamilieAsync();
        var (teil, ort) = (await TeilAsync(familie), await LagerortAsync());
        await using var mcp = await fixture.McpAsync();
        Dictionary<string, object?> Buchung(string art, int menge) => new()
        { ["teilId"] = teil, ["lagerortId"] = ort, ["buchungsart"] = art, ["menge"] = menge, ["benutzer"] = "test" };

        var zugang = await mcp.CallToolAsync("buchen", Buchung("Zugang", 5));
        Assert.True(zugang.IsError is not true, Text(zugang));
        var suche = await mcp.CallToolAsync("teile_suchen", new Dictionary<string, object?> { ["familieId"] = familie });
        Assert.Equal(5m, JsonNode.Parse(Text(suche))!["zeilen"]![0]!["bestand"]!.GetValue<decimal>());

        var zuViel = await mcp.CallToolAsync("buchen", Buchung("Abgang", 6));
        Assert.True(zuViel.IsError);
        Assert.Contains("reicht nicht", Text(zuViel));
    }

    [Fact]
    public async Task Stuecklistenkategorien_bilden_einen_Baum()
    {
        const string Pfad = "/api/stuecklistenkategorien";
        async Task AbgelehntAsync(int? id, StuecklisteKategorieEingabe e, string meldung)
        {
            var antwort = id is null ? await _http.PostAsJsonAsync(Pfad, e) : await _http.PutAsJsonAsync($"{Pfad}/{id}", e);
            Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
            Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
        }
        async Task AendernAsync(int id, StuecklisteKategorieEingabe e) => Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"{Pfad}/{id}", e)).StatusCode);

        var (oben, anders, mitte, unten) = (Name("Oben"), Name("Anders"), Name("Mitte"), Name("Unten"));
        var obenId = await NeuAsync(Pfad, new StuecklisteKategorieEingabe(oben));
        var andersId = await NeuAsync(Pfad, new StuecklisteKategorieEingabe(anders));
        var mitteId = await NeuAsync(Pfad, new StuecklisteKategorieEingabe(mitte, obenId));
        var untenId = await NeuAsync(Pfad, new StuecklisteKategorieEingabe(unten, mitteId));
        await AbgelehntAsync(null, new(Name("K"), 999999), "nicht vorhanden");
        // Dieselbe Bezeichnung ist nur innerhalb einer Kategorie verboten, auch ganz oben.
        await AbgelehntAsync(null, new(oben), "bereits vorhanden");
        await AbgelehntAsync(null, new(mitte, obenId), "bereits vorhanden");
        await NeuAsync(Pfad, new StuecklisteKategorieEingabe(mitte, andersId));
        await AbgelehntAsync(obenId, new(oben, obenId), "unter sich selbst");
        await AbgelehntAsync(obenId, new(oben, untenId), "unter sich selbst");

        var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL"), KategorieId: untenId));
        async Task<string?> KategorieAsync() => (await _http.GetFromJsonAsync<List<StuecklisteDto>>("/api/stuecklisten"))!.Single(l => l.Id == liste).Kategorie;
        Assert.Equal($"{oben} / {mitte} / {unten}", await KategorieAsync());
        await AendernAsync(untenId, new(unten, andersId, false));
        Assert.Equal($"{anders} / {unten}", await KategorieAsync());
        Assert.DoesNotContain((await _http.GetFromJsonAsync<List<StuecklisteKategorieDto>>(Pfad))!, k => k.Id == untenId);
        var satz = (await _http.GetFromJsonAsync<List<StuecklisteKategorieDto>>($"{Pfad}?auchInaktive=true"))!.Single(k => k.Id == untenId);
        Assert.Equal((andersId, false), (satz.ParentId, satz.AktivKz));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/999999", new StuecklisteKategorieEingabe("x"))).StatusCode);
    }

    /// <summary>Eindeutiges Kürzel, es darf nur aus Buchstaben bestehen.</summary>
    private static string Kuerzel() => string.Concat(Guid.NewGuid().ToString("N").Select(c => (char)(c <= '9' ? c - '0' + 'A' : c - 'a' + 'K')));

    private async Task AbgelehntAsync(string pfad, int? id, object e, string meldung)
    {
        var antwort = id is null ? await _http.PostAsJsonAsync(pfad, e) : await _http.PutAsJsonAsync($"{pfad}/{id}", e);
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
    }

    private async Task AendernAsync(string pfad, object e) => Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync(pfad, e)).StatusCode);

    [Fact]
    public async Task Standorte_uebernehmen_Angaben_ueber_mehrere_Ebenen()
    {
        const string Pfad = "/api/kunden";
        async Task<KundeDto> SatzAsync(int id) => (await _http.GetFromJsonAsync<List<KundeDto>>($"{Pfad}?auchInaktive=true"))!.Single(k => k.Id == id);
        var (name, kuerzel) = (Name("Muster"), Kuerzel());
        var haupt = new KundeAngaben(kuerzel.ToLowerInvariant(), "Frau A", "Hauptstr. 1", Rechnungsverfahren: Rechnungsverfahren.Papier, Anmerkung: " ");
        await AbgelehntAsync(Pfad, null, new KundeEingabe(name, new()), "Pflicht");
        await AbgelehntAsync(Pfad, null, new KundeEingabe(name, haupt with { Kuerzel = "Ä1" }), "Buchstaben");
        await AbgelehntAsync(Pfad, null, new KundeEingabe(name, haupt with { Rechnungsverfahren = Rechnungsverfahren.Email }), "E-Mail-Adresse");
        var oben = await NeuAsync(Pfad, new KundeEingabe(name, haupt));
        await AbgelehntAsync(Pfad, null, new KundeEingabe(Name("Anderer"), haupt), "bereits vorhanden");
        await AbgelehntAsync(Pfad, null, new KundeEingabe(name, haupt with { Kuerzel = Kuerzel() }), "bereits vorhanden");

        var mitte = await NeuAsync(Pfad, new KundeEingabe("Werk Ulm", new(Lieferanschrift: "Tor 3"), oben));
        var unten = await NeuAsync(Pfad, new KundeEingabe("Halle 2", new(Ansprechpartner: "Herr B"), mitte));
        var satz = await SatzAsync(unten);
        Assert.Equal($"{name} Werk Ulm Halle 2", satz.Anzeigename);
        Assert.Equal(new KundeAngaben(Ansprechpartner: "Herr B"), satz.Eigene);
        Assert.Equal(new KundeAngaben(kuerzel, "Herr B", "Hauptstr. 1", "Tor 3", Rechnungsverfahren.Papier), satz.Wirksam);
        await AbgelehntAsync(Pfad, oben, new KundeEingabe(name, haupt, unten), "unter sich selbst");
        await AbgelehntAsync(Pfad, null, new KundeEingabe("Halle 2", new(), mitte), "bereits vorhanden");
        await AbgelehntAsync(Pfad, unten, new KundeEingabe("Halle 2", new()), "Pflicht");

        // Änderungen am übergeordneten Kunden wirken bis nach unten.
        await AendernAsync($"{Pfad}/{oben}", new KundeEingabe(name + "x", haupt with { Rechnungsanschrift = "Neue Str. 2", RechnungEmail = "a@example.com" }));
        satz = await SatzAsync(unten);
        Assert.Equal(($"{name}x Werk Ulm Halle 2", "Neue Str. 2"), (satz.Anzeigename, satz.Wirksam.Rechnungsanschrift));
        // Der Standort braucht die E-Mail-Adresse von oben, deshalb kann sie dort nicht mehr entfallen.
        await AendernAsync($"{Pfad}/{mitte}", new KundeEingabe("Werk Ulm", new(Rechnungsverfahren: Rechnungsverfahren.Email), oben));
        await AbgelehntAsync(Pfad, oben, new KundeEingabe(name, haupt), "Werk Ulm");
        Assert.Equal("a@example.com", (await SatzAsync(oben)).Wirksam.RechnungEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/999999", new KundeEingabe("x", haupt with { Kuerzel = Kuerzel() }))).StatusCode);
    }

    [Fact]
    public async Task Name_eines_Standorts_ist_nur_beim_selben_Kunden_eindeutig()
    {
        const string Pfad = "/api/kunden";
        async Task<(string, string)> NamenAsync(int id) =>
            (await _http.GetFromJsonAsync<List<KundeDto>>(Pfad))!.Single(k => k.Id == id) is var k ? (k.Name, k.Anzeigename) : default;
        var (jci, muster) = (Name("JCI"), Name("Muster"));
        var (oben, anderer) = (await KundeAsync(jci), await KundeAsync(muster));
        var dresden = await NeuAsync(Pfad, new KundeEingabe("Dresden", new(), oben));
        Assert.Equal(("Dresden", $"{jci} Dresden"), await NamenAsync(dresden));
        Assert.Equal(("Dresden", $"{muster} Dresden"), await NamenAsync(await NeuAsync(Pfad, new KundeEingabe("Dresden", new(), anderer))));

        // Der vorangestellte Name wird auch dann nicht gespeichert, wenn ihn jemand mit eingibt.
        await AbgelehntAsync(Pfad, null, new KundeEingabe($"{jci} Dresden", new(), oben), "bereits vorhanden");
        await AendernAsync($"{Pfad}/{dresden}", new KundeEingabe($"{jci.ToLowerInvariant()}  Dresden", new(), oben));
        Assert.Equal(("Dresden", $"{jci} Dresden"), await NamenAsync(dresden));
        Assert.Equal(("Halle 2", $"{jci} Dresden Halle 2"), await NamenAsync(await NeuAsync(Pfad, new KundeEingabe($"{jci} Dresden Halle 2", new(), dresden))));
        // Nur ganze Wörter zählen.
        Assert.Equal($"{jci}-Nord", (await NamenAsync(await NeuAsync(Pfad, new KundeEingabe($"{jci}-Nord", new(), oben)))).Item1);

        var auftrag = await NeuAsync("/api/auftraege", new AuftragEingabe(dresden));
        Assert.Equal($"{jci} Dresden", (await _http.GetFromJsonAsync<List<AuftragDto>>("/api/auftraege"))!.Single(a => a.Id == auftrag).Kunde);
    }

    [Fact]
    public async Task Kuerzel_der_Leistung_nur_bei_Reparatur_und_nur_aus_Buchstaben_und_Ziffern()
    {
        async Task<HttpResponseMessage> SendenAsync(int kategorie, string kuerzel) =>
            await _http.PostAsJsonAsync("/api/leistungen", new LeistungEingabe(Name("L"), kategorie, 10, Kuerzel: kuerzel));
        foreach (var (kategorie, kuerzel, meldung) in new[] { (1, "8ÄT", "A–Z"), (1, "8-AT", "A–Z"), (2, "AKKU", "kein Kürzel") })
        {
            var antwort = await SendenAsync(kategorie, kuerzel);
            Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
            Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
        }
        var id = (await (await SendenAsync(1, " 8at16 ")).Content.ReadFromJsonAsync<NeueId>())!.Id;
        Assert.Equal("8AT16", (await _http.GetFromJsonAsync<List<LeistungDto>>("/api/leistungen"))!.Single(l => l.Id == id).Kuerzel);
        // Mehrere Leistungen für dieselbe Karte dürfen dasselbe Kürzel haben.
        Assert.Equal(HttpStatusCode.Created, (await SendenAsync(1, "8AT16")).StatusCode);
    }

    private Task<int> KundeAsync(string? name = null) =>
        NeuAsync("/api/kunden", new KundeEingabe(name ?? Name("Kunde"), new(Kuerzel(), Rechnungsverfahren: Rechnungsverfahren.Papier)));

    [Fact]
    public async Task Auftrag_mit_Status_und_Positionen()
    {
        const string Pfad = "/api/auftraege";
        async Task<AuftragDto> SatzAsync(int id) => (await _http.GetFromJsonAsync<List<AuftragDto>>(Pfad))!.Single(a => a.Id == id);
        async Task<List<AuftragPosDto>> PositionenAsync(int id) => (await _http.GetFromJsonAsync<AuftragDetail>($"{Pfad}/{id}"))!.Positionen;
        var kundeName = Name("Kunde");
        var kunde = await KundeAsync(kundeName);
        await AbgelehntAsync(Pfad, null, new AuftragEingabe(999999), "Kunden wählen");
        var id = await NeuAsync(Pfad, new AuftragEingabe(kunde));
        var zweiter = await NeuAsync(Pfad, new AuftragEingabe(kunde, AuftragStatus.Angeboten));
        var neu = await SatzAsync(id);
        Assert.Equal((kundeName, AuftragStatus.Beauftragt, 0), (neu.Kunde, neu.Status, neu.Positionen));
        Assert.True((await SatzAsync(zweiter)).Nummer > neu.Nummer);

        // Nur ein Statuswechsel setzt den Zeitpunkt neu.
        await AendernAsync($"{Pfad}/{id}", new AuftragEingabe(kunde, AuftragStatus.Beauftragt, "4711", new(2026, 12, 1), " eilig "));
        var geaendert = await SatzAsync(id);
        Assert.Equal((neu.StatusSeit, "4711", new DateOnly(2026, 12, 1), "eilig"), (geaendert.StatusSeit, geaendert.KundenAuftragNr, geaendert.Auftragseingang, geaendert.Bemerkung));
        await AendernAsync($"{Pfad}/{id}", new AuftragEingabe(kunde, AuftragStatus.InArbeit));
        Assert.True((await SatzAsync(id)).StatusSeit > neu.StatusSeit);

        var leistung = await NeuAsync("/api/leistungen", new LeistungEingabe(Name("L"), 1, 195));
        await AbgelehntAsync($"{Pfad}/{id}/positionen", null, new AuftragPosEingabe(leistung, 0), "größer als 0");
        await AbgelehntAsync($"{Pfad}/{id}/positionen", null, new AuftragPosEingabe(leistung, 1, 1.234m), "Nachkommastellen");
        await AbgelehntAsync($"{Pfad}/{id}/positionen", null, new AuftragPosEingabe(999999, 1), "Leistung wählen");
        var erste = await NeuAsync($"{Pfad}/{id}/positionen", new AuftragPosEingabe(leistung, 4, KundenPosition: "10"));
        var zweite = await NeuAsync($"{Pfad}/{id}/positionen", new AuftragPosEingabe(leistung, 1.5m, 100));
        // Eine spätere Preisänderung an der Leistung wirkt nicht auf den Auftrag.
        await AendernAsync($"/api/leistungen/{leistung}", new LeistungEingabe(Name("L"), 1, 250));
        Assert.Equal([(erste, 4m, 195m, "10"), (zweite, 1.5m, 100m, null)], (await PositionenAsync(id)).Select(p => (p.Id, p.Menge, p.Preis, p.KundenPosition)));
        await AendernAsync($"{Pfad}/{id}/positionen/{erste}", new AuftragPosEingabe(leistung, 4, 195, "10", true));
        Assert.Equal((2, 1), ((await SatzAsync(id)).Positionen, (await SatzAsync(id)).Erledigt));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/{zweiter}/positionen/{erste}", new AuftragPosEingabe(leistung, 1))).StatusCode);

        // Abgeschlossen sind die Positionen gesperrt, nach dem Zurücksetzen nicht mehr.
        await AendernAsync($"{Pfad}/{id}", new AuftragEingabe(kunde, AuftragStatus.Abgerechnet));
        await AbgelehntAsync($"{Pfad}/{id}/positionen", null, new AuftragPosEingabe(leistung, 1), "abgeschlossen");
        await AbgelehntAsync($"{Pfad}/{id}/positionen", zweite, new AuftragPosEingabe(leistung, 1), "abgeschlossen");
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync($"{Pfad}/{id}/positionen/{zweite}")).StatusCode);
        await AendernAsync($"{Pfad}/{id}", new AuftragEingabe(kunde, AuftragStatus.InArbeit));
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"{Pfad}/{id}/positionen/{zweite}")).StatusCode);
        Assert.Equal([erste], (await PositionenAsync(id)).Select(p => p.Id));
        foreach (var pfad in new[] { $"{Pfad}/999999", $"{Pfad}/999999/verfuegbarkeit" })
            Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(pfad)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsJsonAsync($"{Pfad}/999999/positionen", new AuftragPosEingabe(leistung, 1))).StatusCode);

        var upload = await _http.PostAsync($"{Pfad}/{id}/dokumente?art=Pdf&name=Bestellung", new ByteArrayContent([.. "%PDF-1.7"u8]));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        Assert.Equal("Bestellung", Assert.Single((await _http.GetFromJsonAsync<AuftragDetail>($"{Pfad}/{id}"))!.Dokumente).Name);
        Assert.Empty((await _http.GetFromJsonAsync<AuftragDetail>($"{Pfad}/{zweiter}"))!.Dokumente);
    }

    [Fact]
    public async Task Auftraege_gleichzeitig_anlegen_vergibt_jede_Nummer_einmal()
    {
        var kunde = await KundeAsync();
        var ids = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => NeuAsync("/api/auftraege", new AuftragEingabe(kunde))));
        var nummern = (await _http.GetFromJsonAsync<List<AuftragDto>>("/api/auftraege"))!.Where(a => ids.Contains(a.Id)).Select(a => a.Nummer);
        Assert.Equal(8, nummern.Distinct().Count());
    }

    [Fact]
    public async Task Auftragsbedarf_zaehlt_offene_Positionen_zusammen()
    {
        var (teil, variantenteil) = (await TeilAsync(), await TeilAsync());
        await ZugangAsync(teil, await LagerortAsync(), 10);
        async Task<int> LeistungAsync(decimal menge, string? name = null)
        {
            var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL")));
            await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(teil, menge, "C1"));
            await NeuAsync($"/api/stuecklisten/{liste}/positionen", new PositionEingabe(variantenteil, 1, "C2", "Lüfter defekt"));
            return await NeuAsync("/api/leistungen", new LeistungEingabe(name ?? Name("L"), 1, 10, StuecklisteId: liste));
        }
        var (erste, zweite, ohneName) = (await LeistungAsync(2), await LeistungAsync(1), Name("Ohne"));
        var ohne = await NeuAsync("/api/leistungen", new LeistungEingabe(ohneName, 1, 10));
        var id = await NeuAsync("/api/auftraege", new AuftragEingabe(await KundeAsync()));
        Task PosAsync(int leistung, decimal menge, bool erledigt = false) => NeuAsync($"/api/auftraege/{id}/positionen", new AuftragPosEingabe(leistung, menge, ErledigtKz: erledigt));
        await PosAsync(erste, 4);
        await PosAsync(zweite, 3);
        await PosAsync(erste, 100, true);
        await PosAsync(ohne, 1);
        var bedarf = (await _http.GetFromJsonAsync<AuftragBedarf>($"/api/auftraege/{id}/verfuegbarkeit"))!;
        var zeile = Assert.Single(bedarf.Teile);
        Assert.Equal((teil, 11m, 10m, 1m), (zeile.TeilId, zeile.Benoetigt, zeile.Bestand, zeile.Fehlt));
        Assert.Equal([ohneName], bedarf.OhneStueckliste);
    }

    [Fact]
    public async Task Leistungskategorien_erben_ihre_Leistungsart()
    {
        async Task AbgelehntAsync(int? id, LeistungKategorieEingabe e, string meldung)
        {
            var antwort = id is null ? await _http.PostAsJsonAsync("/api/leistungskategorien", e) : await _http.PutAsJsonAsync($"/api/leistungskategorien/{id}", e);
            Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
            Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
        }
        async Task<LeistungKategorieDto> SatzAsync(int id) => (await _http.GetFromJsonAsync<List<LeistungKategorieDto>>("/api/leistungskategorien?auchInaktive=true"))!.Single(k => k.Id == id);
        async Task AendernAsync(int id, LeistungKategorieEingabe e) => Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/leistungskategorien/{id}", e)).StatusCode);

        Assert.Equal((Leistungsart.Reparatur, Leistungsart.Produkt, Leistungsart.Dienstleistung), ((await SatzAsync(1)).Leistungsart, (await SatzAsync(2)).Leistungsart, (await SatzAsync(3)).Leistungsart));
        var (oben, mitte, unten) = (Name("Oben"), Name("Mitte"), Name("Unten"));
        await AbgelehntAsync(null, new(oben), "Leistungsart wählen");
        await AbgelehntAsync(null, new(oben, 999999), "nicht vorhanden");
        var obenId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(oben, null, Leistungsart.Reparatur));
        await AbgelehntAsync(null, new(oben, null, Leistungsart.Produkt), "bereits vorhanden");
        // Eine angegebene Leistungsart zählt unterhalb nicht.
        var mitteId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(mitte, obenId, Leistungsart.Produkt));
        var untenId = await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(unten, mitteId));
        Assert.Equal(Leistungsart.Reparatur, (await SatzAsync(untenId)).Leistungsart);
        // Dieselbe Bezeichnung ist nur innerhalb einer Kategorie verboten.
        await AbgelehntAsync(null, new(mitte, obenId), "bereits vorhanden");
        await NeuAsync("/api/leistungskategorien", new LeistungKategorieEingabe(mitte, 2));
        await AbgelehntAsync(obenId, new(oben, untenId), "unter sich selbst");
        await AbgelehntAsync(obenId, new(oben, obenId), "unter sich selbst");

        await AendernAsync(obenId, new(oben, null, Leistungsart.Produkt));
        Assert.Equal(Leistungsart.Produkt, (await SatzAsync(untenId)).Leistungsart);
        await AendernAsync(obenId, new(oben, null, Leistungsart.Reparatur));

        var leistung = await NeuAsync("/api/leistungen", new LeistungEingabe(Name("L"), untenId, 10));
        await AbgelehntAsync(obenId, new(oben, null, Leistungsart.Produkt), "nicht mehr geändert");
        await AbgelehntAsync(mitteId, new(mitte, 2), "nicht mehr geändert");
        // Verschieben innerhalb derselben Art und Umbenennen bleiben möglich.
        await AendernAsync(mitteId, new(mitte, 1));
        await AendernAsync(obenId, new(oben + "x", null, Leistungsart.Produkt, false));
        Assert.Equal($"Reparatur / {mitte} / {unten}", (await _http.GetFromJsonAsync<List<LeistungDto>>("/api/leistungen"))!.Single(l => l.Id == leistung).Kategorie);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync("/api/leistungskategorien/999999", new LeistungKategorieEingabe("x", 1))).StatusCode);
    }

    [Fact]
    public async Task Leistung_prueft_Preis_und_Felder_ihrer_Leistungsart()
    {
        var name = Name("L");
        var liste = await NeuAsync("/api/stuecklisten", new StuecklisteEingabe(Name("SL")));
        async Task AbgelehntAsync(LeistungEingabe e, string meldung)
        {
            var antwort = await _http.PostAsJsonAsync("/api/leistungen", e);
            Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
            Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
        }
        await AbgelehntAsync(new(" ", 1, 1), "Bezeichnung");
        await AbgelehntAsync(new(name, 999999, 1), "Kategorie wählen");
        await AbgelehntAsync(new(name, 1, -0.01m), "zwischen 0");
        await AbgelehntAsync(new(name, 1, LeistungRegeln.MaxPreis + 1), "zwischen 0");
        await AbgelehntAsync(new(name, 1, 1.005m), "zwei Nachkommastellen");
        await AbgelehntAsync(new(name, 2, 1, ReparaturText: "Elkos getauscht"), "keinen Reparatur-Text");
        await AbgelehntAsync(new(name, 3, 1, StuecklisteId: liste), "keine Stückliste");
        await AbgelehntAsync(new(name, 1, 1, StuecklisteId: 999999), "nicht vorhanden");
        await NeuAsync("/api/leistungen", new LeistungEingabe(Name("L"), 2, 0, StuecklisteId: liste));

        var id = await NeuAsync("/api/leistungen", new LeistungEingabe($" {name} ", 1, LeistungRegeln.MaxPreis, " ", "Karte\r\nrepariert", "Elkos getauscht", liste, 10));
        async Task<LeistungDto?> SatzAsync(string filter = "") => (await _http.GetFromJsonAsync<List<LeistungDto>>($"/api/leistungen{filter}"))!.SingleOrDefault(l => l.Id == id);
        Assert.Equal(new(id, name, 1, "Reparatur", Leistungsart.Reparatur, LeistungRegeln.MaxPreis, null, "Karte\nrepariert", "Elkos getauscht", liste, 10, true), await SatzAsync());
        await AbgelehntAsync(new(name, 1, 1), "bereits vorhanden");
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PutAsJsonAsync($"/api/leistungen/{id}", new LeistungEingabe(name, 2, 1, ReparaturText: "noch da"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/leistungen/{id}", new LeistungEingabe(name, 3, 5, AktivKz: false))).StatusCode);
        Assert.Null(await SatzAsync());
        Assert.Equal((Leistungsart.Dienstleistung, null, false), ((await SatzAsync("?auchInaktive=true"))!.Leistungsart, (await SatzAsync("?auchInaktive=true"))!.StuecklisteId, (await SatzAsync("?auchInaktive=true"))!.AktivKz));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync("/api/leistungen/999999", new LeistungEingabe(name, 1, 1))).StatusCode);
    }
}
