using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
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
}
