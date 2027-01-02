using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ngBVA.Service;
using ngBVA.Web.Components;
using ngBVA.Web.Components.Dialoge;
using ngBVA.Web.Components.Layout;
using ngBVA.Web.Components.Seiten;
using Testcontainers.PostgreSql;

namespace ngBVA.Web.Tests;

/// <summary>Echter Service mit echter Datenbank, damit Oberfläche und Schnittstelle zusammen geprüft werden.</summary>
public class ServiceFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private WebApplicationFactory<FehlerBehandlung> _factory = null!;
    public ServiceClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _factory = new WebApplicationFactory<FehlerBehandlung>()
            .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Ngbva", _container.GetConnectionString())
                .UseSetting("Dokumente:Pfad", Path.Combine(Path.GetTempPath(), "ngbva-tests")));
        Client = new ServiceClient(_factory.CreateClient());
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _container.DisposeAsync();
    }
}

public class DialogTests : BunitContext, IClassFixture<ServiceFixture>
{
    private readonly ServiceClient _client;
    private readonly IConfigurationRoot _konfiguration = new ConfigurationBuilder().AddInMemoryCollection().Build();
    private int _geschlossen;

    public DialogTests(ServiceFixture fixture)
    {
        _client = fixture.Client;
        Services.AddSingleton(_client);
        Services.AddScoped<Sitzung>();
        Services.AddSingleton<IConfiguration>(_konfiguration);
        JSInterop.Mode = JSRuntimeMode.Loose;
        DefaultWaitTimeout = TimeSpan.FromSeconds(5);
    }

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";

    private IRenderedComponent<TDialog> Oeffnen<TDialog>(object? satz = null) where TDialog : IComponent
    {
        _geschlossen = 0;
        var cut = Render<TDialog>(p =>
        {
            if (satz is not null)
                p.TryAdd("Satz", satz);
            p.TryAdd("Geschlossen", EventCallback.Factory.Create(this, () => _geschlossen++));
        });
        cut.WaitForElement("[name=bezeichnung]");
        return cut;
    }

    private async Task SpeichernAsync<T>(IRenderedComponent<T> cut, bool erfolgreich = true) where T : IComponent
    {
        await cut.Find("form").SubmitAsync();
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(erfolgreich, _geschlossen == 1);
            Assert.Equal(erfolgreich, cut.FindAll("[role=alert]").Count == 0);
        });
    }

    private Task<List<T>> ListeAsync<T>(string pfad) => _client.HolenAsync<List<T>>($"api/{pfad}?auchInaktive=true");
    private Task<int> FamilieAsync(string? name = null, int? parent = null) => _client.AnlegenAsync("api/familien", new FamilieEingabe(name ?? Name("F"), parent));
    private Task<int> MerkmalAsync(int? einheiten = null) => _client.AnlegenAsync("api/merkmale", new MerkmalNeu(Name("M"), MerkmalTyp.Variabel, einheiten));

    private async Task<(int Katalog, int Nano, int Mikro)> FaradAsync()
    {
        var katalog = await _client.AnlegenAsync("api/einheitkataloge", new StammEingabe(Name("Kapazität")));
        return (katalog, await _client.AnlegenAsync($"api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("nF", 0.000000001m)),
            await _client.AnlegenAsync($"api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("µF", 0.000001m)));
    }

    [Fact]
    public async Task Einheiten_Katalog_mit_Vorsaetzen_anlegen_und_Einheit_entfernen()
    {
        var name = Name("Kapazität");
        var cut = Oeffnen<EinheitKatalogDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=basis]").InputAsync("F");
        await cut.Find("[data-aktion=vorsaetze]").ClickAsync();
        await cut.Find("[name=neue-einheit]").InputAsync("cF");
        await cut.Find("[name=faktor]").InputAsync("0,01");
        await cut.Find("[data-aktion=einheit-hinzu]").ClickAsync();
        await SpeichernAsync(cut);

        var satz = (await ListeAsync<StammDto>("einheitkataloge")).Single(x => x.Bezeichnung == name);
        var einheiten = await _client.HolenAsync<List<EinheitDto>>($"api/einheitkataloge/{satz.Id}/einheiten");
        Assert.Equal(["pF", "nF", "µF", "mF", "cF", "F", "kF", "MF"], einheiten.Select(e => e.Bezeichnung));
        Assert.Equal(0.000001m, einheiten.Single(e => e.Bezeichnung == "µF").Faktor);

        var aendern = Oeffnen<EinheitKatalogDialog>(satz);
        await aendern.Find("[data-aktion=einheit-weg]").ClickAsync();
        await SpeichernAsync(aendern);
        Assert.Equal(7, (await _client.HolenAsync<List<EinheitDto>>($"api/einheitkataloge/{satz.Id}/einheiten")).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Einheiten_Katalog_nur_mit_Basiseinheit(bool mitButton)
    {
        var name = Name("Temperatur");
        var cut = Oeffnen<EinheitKatalogDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=basis]").InputAsync("°C");
        if (mitButton)
            await cut.Find("[data-aktion=basis]").ClickAsync();
        await SpeichernAsync(cut);

        var id = (await ListeAsync<StammDto>("einheitkataloge")).Single(x => x.Bezeichnung == name).Id;
        var einheit = Assert.Single(await _client.HolenAsync<List<EinheitDto>>($"api/einheitkataloge/{id}/einheiten"));
        Assert.Equal(("°C", 1m), (einheit.Bezeichnung, einheit.Faktor));
    }

    [Fact]
    public async Task Lagerort_anlegen_und_deaktivieren()
    {
        var name = Name("Ort");
        var neu = Oeffnen<LagerortDialog>();
        await neu.Find("[name=bezeichnung]").ChangeAsync(name);
        await SpeichernAsync(neu);
        var satz = Assert.Single(await ListeAsync<StammDto>("lagerorte"), x => x.Bezeichnung == name);
        Assert.True(satz.AktivKz);

        var aendern = Oeffnen<LagerortDialog>(satz);
        await aendern.Find("[name=aktiv]").ChangeAsync(false);
        await SpeichernAsync(aendern);
        Assert.False((await ListeAsync<StammDto>("lagerorte")).Single(x => x.Id == satz.Id).AktivKz);
    }

    [Fact]
    public async Task Fehler_des_Service_bleibt_im_Dialog_sichtbar()
    {
        var name = Name("Ort");
        await _client.AnlegenAsync("api/lagerorte", new StammEingabe(name));
        var cut = Oeffnen<LagerortDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await SpeichernAsync(cut, erfolgreich: false);
        Assert.Contains("bereits vorhanden", cut.Find("[role=alert]").TextContent);
    }

    [Fact]
    public async Task Abbrechen_speichert_nichts()
    {
        var name = Name("Ort");
        var cut = Oeffnen<LagerortDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[data-aktion=abbrechen]").ClickAsync();
        Assert.Equal(1, _geschlossen);
        Assert.DoesNotContain(await ListeAsync<StammDto>("lagerorte"), x => x.Bezeichnung == name);
    }

    [Fact]
    public async Task Lieferant_anlegen()
    {
        var name = Name("SCHUKAT");
        var cut = Oeffnen<LieferantDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=kontaktdaten]").ChangeAsync("Monheim");
        await SpeichernAsync(cut);
        Assert.Equal("Monheim", (await ListeAsync<LieferantDto>("lieferanten")).Single(x => x.Name == name).Kontaktdaten);
    }

    [Fact]
    public async Task Katalog_mit_Werten_in_einem_Schritt_anlegen()
    {
        var name = Name("Bauform");
        var cut = Oeffnen<KatalogDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        foreach (var wert in new[] { "radial", "axial" })
        {
            await cut.Find("[name=neuer-wert]").InputAsync(wert);
            await cut.Find("[data-aktion=wert-hinzu]").ClickAsync();
        }
        await SpeichernAsync(cut);
        var id = (await ListeAsync<StammDto>("kataloge")).Single(x => x.Bezeichnung == name).Id;
        Assert.Equal(["axial", "radial"], (await _client.HolenAsync<List<KatalogwertDto>>($"api/kataloge/{id}/werte")).Select(w => w.Wert));
    }

    [Fact]
    public async Task Merkmal_attributiv_mit_Katalog_anlegen()
    {
        var katalog = await _client.AnlegenAsync("api/kataloge", new StammEingabe(Name("K")));
        var name = Name("M");
        var cut = Oeffnen<MerkmalDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        Assert.NotEmpty(cut.FindAll("[name=einheiten]"));
        await cut.Find("[name=typ]").ChangeAsync(nameof(MerkmalTyp.Attributiv));
        Assert.Empty(cut.FindAll("[name=einheiten]"));
        await cut.Find("[name=katalog]").ChangeAsync(katalog.ToString());
        await SpeichernAsync(cut);
        var satz = (await ListeAsync<MerkmalDto>("merkmale")).Single(x => x.Bezeichnung == name);
        Assert.Equal((MerkmalTyp.Attributiv, (int?)katalog), (satz.Typ, satz.KatalogId));
        Assert.True(Oeffnen<MerkmalDialog>(satz).Find("[name=typ]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Familie_mit_eigenem_und_geerbtem_Merkmal()
    {
        var (geerbt, eigen) = (await MerkmalAsync(), await MerkmalAsync());
        var oben = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{oben}/merkmale/{geerbt}");
        var name = Name("F");
        var cut = Oeffnen<FamilieDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=parent]").ChangeAsync(oben.ToString());
        cut.WaitForAssertion(() => Assert.Contains("geerbt", cut.Find($"[data-merkmal='{geerbt}']").TextContent));
        Assert.Empty(cut.FindAll($"[data-merkmal='{geerbt}'] button"));
        Assert.Empty(cut.FindAll($"[name=merkmal-neu] option[value='{geerbt}']"));
        await cut.Find("[name=merkmal-neu]").ChangeAsync(eigen.ToString());
        await cut.Find("[data-aktion=merkmal-hinzu]").ClickAsync();
        await SpeichernAsync(cut);

        var satz = (await ListeAsync<FamilieDto>("familien")).Single(x => x.Bezeichnung == name);
        Assert.Equal(oben, satz.ParentId);
        Assert.Equal([eigen], (await _client.HolenAsync<List<MerkmalDto>>($"api/familien/{satz.Id}/merkmale?nurEigene=true")).Select(m => m.Id));

        var aendern = Oeffnen<FamilieDialog>(satz);
        await aendern.Find($"[data-merkmal='{eigen}'] [data-aktion=entfernen]").ClickAsync();
        await SpeichernAsync(aendern);
        Assert.Equal([geerbt], (await _client.HolenAsync<List<MerkmalDto>>($"api/familien/{satz.Id}/merkmale")).Select(m => m.Id));
    }

    [Fact]
    public async Task Reihenfolge_der_Merkmale_mit_Pfeilen_aendern()
    {
        var (a, b, c, doppelt) = (await MerkmalAsync(), await MerkmalAsync(), await MerkmalAsync(), await MerkmalAsync());
        var oben = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{oben}/merkmale", new[] { doppelt });
        var name = Name("F");
        var familie = await FamilieAsync(name, oben);
        await _client.AendernAsync($"api/familien/{familie}/merkmale", new[] { a, doppelt, b, c });
        var satz = (await ListeAsync<FamilieDto>("familien")).Single(x => x.Id == familie);

        var cut = Oeffnen<FamilieDialog>(satz);
        int[] Liste() => [.. cut.FindAll("[data-merkmal]").Select(x => int.Parse(x.GetAttribute("data-merkmal")!))];
        AngleSharp.Dom.IElement Knopf(int id, string aktion) => cut.Find($"[data-merkmal='{id}'] [data-aktion={aktion}]");
        cut.WaitForAssertion(() => Assert.Equal([a, b, c, doppelt], Liste()));
        Assert.True(Knopf(a, "hoch").HasAttribute("disabled"));
        Assert.True(Knopf(c, "runter").HasAttribute("disabled"));

        await Knopf(c, "hoch").ClickAsync();
        await Knopf(c, "hoch").ClickAsync();
        await Knopf(a, "runter").ClickAsync();
        Assert.Equal([c, b, a, doppelt], Liste());
        await SpeichernAsync(cut);

        async Task<IEnumerable<int>> Gespeichert(string zusatz) =>
            (await _client.HolenAsync<List<MerkmalDto>>($"api/familien/{familie}/merkmale{zusatz}")).Select(m => m.Id);
        Assert.Equal([c, b, a, doppelt], await Gespeichert(""));
        Assert.Contains(doppelt, await Gespeichert("?nurEigene=true"));
    }

    [Fact]
    public async Task Teil_mit_Merkmal_und_Lieferant_anlegen_und_aendern()
    {
        var farad = await FaradAsync();
        var merkmal = await MerkmalAsync(farad.Katalog);
        var familie = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{familie}/merkmale/{merkmal}");
        var lieferant = await _client.AnlegenAsync("api/lieferanten", new LieferantEingabe(Name("L")));
        var name = Name("Teil");

        var cut = Oeffnen<TeilDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=min]").ChangeAsync("5");
        await cut.Find("[name=familie]").ChangeAsync(familie.ToString());
        await cut.WaitForElement($"[name=merkmal-{merkmal}]").ChangeAsync("4,7");
        await cut.Find($"[name=einheit-{merkmal}]").ChangeAsync(farad.Mikro.ToString());
        await cut.Find("[name=lieferant]").ChangeAsync(lieferant.ToString());
        await cut.Find("[name=artikelnummer]").ChangeAsync("Y3754");
        await cut.Find("[name=preis]").ChangeAsync("7.05");
        await cut.Find("[data-aktion=lieferant-hinzu]").ClickAsync();
        await SpeichernAsync(cut);

        var zeile = Assert.Single((await _client.TeileSuchenAsync(new(name))).Zeilen);
        var detail = await _client.HolenAsync<TeilDetail>($"api/teile/{zeile.Id}");
        Assert.Equal(5m, zeile.MinBestand);
        Assert.Equal((4.7m, "µF"), (Assert.Single(detail.Merkmale).Zahl!.Value, detail.Merkmale[0].Einheit));
        Assert.Equal(7.05m, Assert.Single(detail.Lieferanten).Einzelpreis);

        var aendern = Oeffnen<TeilDialog>(zeile);
        Assert.Equal("4,7", aendern.Find($"[name=merkmal-{merkmal}]").GetAttribute("value"));
        await aendern.Find($"[name=merkmal-{merkmal}]").ChangeAsync("");
        await aendern.Find("[data-aktion=lieferant-weg]").ClickAsync();
        await SpeichernAsync(aendern);
        detail = await _client.HolenAsync<TeilDetail>($"api/teile/{zeile.Id}");
        Assert.Empty(detail.Merkmale);
        Assert.Empty(detail.Lieferanten);
    }

    [Fact]
    public async Task Merkmal_mit_Einheit_verlangt_Zahl_und_Einheit_und_erneutes_Speichern_legt_nicht_doppelt_an()
    {
        var farad = await FaradAsync();
        var merkmal = await MerkmalAsync(farad.Katalog);
        var familie = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{familie}/merkmale/{merkmal}");
        var name = Name("Teil");
        var cut = Oeffnen<TeilDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=familie]").ChangeAsync(familie.ToString());
        await cut.WaitForElement($"[name=merkmal-{merkmal}]").ChangeAsync("10k");
        await SpeichernAsync(cut, erfolgreich: false);
        await cut.Find($"[name=merkmal-{merkmal}]").ChangeAsync("10");
        await SpeichernAsync(cut, erfolgreich: false);
        await cut.Find($"[name=einheit-{merkmal}]").ChangeAsync(farad.Nano.ToString());
        await SpeichernAsync(cut);
        Assert.Single((await _client.TeileSuchenAsync(new(name))).Zeilen);
    }

    [Fact]
    public async Task Standardeinheit_des_Merkmals_ist_beim_neuen_Teil_vorausgewaehlt()
    {
        var farad = await FaradAsync();
        var name = Name("Kap");
        var merkmalDialog = Oeffnen<MerkmalDialog>();
        await merkmalDialog.Find("[name=bezeichnung]").ChangeAsync(name);
        await merkmalDialog.Find("[name=einheiten]").ChangeAsync(farad.Katalog.ToString());
        await merkmalDialog.Find("[name=standardeinheit]").ChangeAsync(farad.Mikro.ToString());
        await SpeichernAsync(merkmalDialog);
        var merkmal = (await ListeAsync<MerkmalDto>("merkmale")).Single(x => x.Bezeichnung == name);
        Assert.Equal(farad.Mikro, merkmal.StandardEinheitId);
        Assert.Equal(farad.Mikro.ToString(), Oeffnen<MerkmalDialog>(merkmal).Find("[name=standardeinheit]").GetAttribute("value"));

        var familie = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{familie}/merkmale/{merkmal.Id}");
        var teilName = Name("Teil");
        var cut = Oeffnen<TeilDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(teilName);
        await cut.Find("[name=familie]").ChangeAsync(familie.ToString());
        await cut.Find($"[name=merkmal-{merkmal.Id}]").ChangeAsync("100");
        await SpeichernAsync(cut);
        var zeile = Assert.Single((await _client.TeileSuchenAsync(new(teilName))).Zeilen);
        Assert.Equal("µF", Assert.Single((await _client.HolenAsync<TeilDetail>($"api/teile/{zeile.Id}")).Merkmale).Einheit);
    }

    [Fact]
    public async Task Stueckliste_unter_der_Liste_anlegen_und_pflegen()
    {
        var (teilName, anderes, name, kategorie) = (Name("Teil"), Name("Teil"), Name("SL"), Name("Kat"));
        var familie = await FamilieAsync();
        await _client.AnlegenAsync("api/teile", new TeilEingabe(teilName, familie, "Elko"));
        await _client.AnlegenAsync("api/teile", new TeilEingabe(anderes, familie));
        var kategorieId = await _client.AnlegenAsync("api/stuecklistenkategorien", new StuecklisteKategorieEingabe(kategorie));
        var unterkategorie = await _client.AnlegenAsync("api/stuecklistenkategorien", new StuecklisteKategorieEingabe(Name("Unter"), kategorieId));
        var (ohne, unten) = (Name("Ohne"), Name("Unten"));
        await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(ohne));
        await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(unten, KategorieId: unterkategorie));
        var cut = Render<Stuecklisten>();
        string[] Zeilen() => [.. cut.FindAll(".app-teile tbody tr").Select(z => z.Children[1].TextContent)];
        cut.WaitForElement($"[name=kategorie-filter] option[value='{kategorieId}']");
        Assert.DoesNotContain("Bearbeiten", cut.Markup);
        Assert.Empty(cut.FindAll("input[name=spalte-Bezeichnung]"));

        await cut.Find("[name=kategorie-filter]").ChangeAsync(unterkategorie.ToString());
        Assert.Equal([unten], Zeilen());

        // Suche und Filter dürfen die neue Stückliste nicht verstecken.
        await cut.Find("[name=kategorie-filter]").ChangeAsync("0");
        Assert.Contains(ohne, Zeilen());
        Assert.DoesNotContain(unten, Zeilen());
        await cut.Find(".app-suche[type=search]").InputAsync("gibt es nicht");
        await cut.Find("[data-aktion=neu]").ClickAsync();
        Assert.Empty(cut.FindAll("[data-bereich=positionen]"));
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=kategorie]").ChangeAsync(kategorieId.ToString());
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForElement("[data-bereich=positionen]");
        var satz = (await ListeAsync<StuecklisteDto>("stuecklisten")).Single(x => x.Bezeichnung == name);
        Assert.Equal(kategorieId, satz.KategorieId);
        Assert.Equal($"{satz.Id} · {name}", cut.Find(".app-detail h2").TextContent);
        Assert.Contains(name, Zeilen());
        // Der Filter schließt Unterkategorien ein.
        await cut.Find("[name=kategorie-filter]").ChangeAsync(kategorieId.ToString());
        Assert.Equal(new[] { name, unten }.Order(), Zeilen().Order());

        Task<List<PositionDto>> Positionen() => _client.HolenAsync<List<PositionDto>>($"api/stuecklisten/{satz.Id}/positionen");
        Task Speichern() => cut.Find("[data-bereich=positionen] form").SubmitAsync();
        void ZeilenAnzahl(int n) => cut.WaitForAssertion(() => Assert.Equal(n, cut.FindAll("[data-bereich=positionen] tbody tr").Count));
        async Task TeilWaehlen(string teil)
        {
            await cut.Find("[name=teil-suche]").InputAsync(teil);
            await cut.WaitForElement("[data-aktion=teil-waehlen]").ClickAsync();
            Assert.Equal(teil, cut.Find("[name=teil-suche]").GetAttribute("value"));
        }
        await Speichern();
        cut.WaitForAssertion(() => Assert.Contains("aus der Trefferliste", cut.Find("[role=alert]").TextContent));
        await TeilWaehlen(teilName);
        await cut.Find("[name=menge]").ChangeAsync("2");
        await cut.Find("[name=position]").ChangeAsync("C1");
        await Speichern();
        ZeilenAnzahl(1);
        Assert.Equal("", cut.Find("[name=teil-suche]").GetAttribute("value") ?? "");
        await TeilWaehlen(anderes);
        await cut.Find("[name=variante]").ChangeAsync("Kein Ausgang");
        await Speichern();
        ZeilenAnzahl(2);
        Assert.Single(cut.FindAll("#varianten option"));

        // Abbrechen verwirft auch einen Suchtext ohne gewähltes Teil.
        await cut.Find("[data-bereich=positionen] tbody tr").ClickAsync();
        await cut.Find("[name=teil-suche]").InputAsync(anderes);
        cut.WaitForElement("[data-aktion=teil-waehlen]");
        await cut.Find("[data-aktion=position-abbrechen]").ClickAsync();
        Assert.Equal("", cut.Find("[name=teil-suche]").GetAttribute("value") ?? "");
        Assert.Empty(cut.FindAll("[data-aktion=teil-waehlen]"));

        // Ungespeicherte Kopfdaten überstehen das Ändern einer Position.
        await cut.Find("[name=beschreibung]").ChangeAsync("neu");
        await cut.FindAll("[data-bereich=positionen] tbody tr").Single(z => z.TextContent.Contains("C1")).ClickAsync();
        Assert.Equal((teilName, "2"), (cut.Find("[name=teil-suche]").GetAttribute("value"), cut.Find("[name=menge]").GetAttribute("value")));
        await cut.Find("[name=menge]").ChangeAsync("3");
        await Speichern();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-aktion=position-entfernen]")));
        Assert.Equal([(3m, "C1", null), (1m, null, "Kein Ausgang")], (await Positionen()).OrderByDescending(p => p.Menge).Select(p => (p.Menge, p.Position, p.Variante)));
        Assert.Equal("neu", cut.Find("[name=beschreibung]").GetAttribute("value"));

        await cut.FindAll("[data-bereich=positionen] tbody tr").Single(z => z.TextContent.Contains("C1")).ClickAsync();
        await cut.Find("[data-aktion=position-entfernen]").ClickAsync();
        await cut.WaitForElement("dialog form").SubmitAsync();
        ZeilenAnzahl(1);
        Assert.Equal("Kein Ausgang", Assert.Single(await Positionen()).Variante);
    }

    [Fact]
    public async Task Stueckliste_pruefen_und_ausbuchen()
    {
        var familie = await FamilieAsync();
        var (a, b) = (await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("A"), familie)), await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("B"), familie)));
        var (ort1, ort2) = (await _client.AnlegenAsync("api/lagerorte", new StammEingabe(Name("O1"))), await _client.AnlegenAsync("api/lagerorte", new StammEingabe(Name("O2"))));
        Task Zugang(int teil, int ort, decimal menge) => _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ort, Buchungsart.Zugang, menge, "test"));
        await Zugang(a, ort1, 3);
        await Zugang(a, ort2, 9);
        await Zugang(b, ort1, 1);
        var name = Name("SL");
        var liste = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(name));
        await _client.AnlegenAsync($"api/stuecklisten/{liste}/positionen", new PositionEingabe(a, 2));
        await _client.AnlegenAsync($"api/stuecklisten/{liste}/positionen", new PositionEingabe(b, 1, null, "V&1"));

        var cut = Render<Stuecklisten>();
        await cut.WaitForElement(".app-suche[type=search]").InputAsync(name);
        await cut.WaitForElement(".app-teile tbody tr").ClickAsync();
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-aktion=pruefen]").HasAttribute("disabled")));
        void Bedarf(int zeilen, string text) => cut.WaitForAssertion(() =>
        {
            Assert.Equal(zeilen, cut.FindAll("[data-bereich=bedarf] tbody tr").Count);
            Assert.Contains(text, cut.Find("dialog [role=status]").TextContent);
        });

        await cut.Find("[data-aktion=pruefen]").ClickAsync();
        Bedarf(1, "Alle Teile");
        Assert.Empty(cut.FindAll("dialog [type=submit]"));
        await cut.Find("dialog [name=variante]").ChangeAsync("V&1");
        Bedarf(2, "Alle Teile");
        await cut.Find("dialog [name=anzahl]").ChangeAsync("2");
        Bedarf(2, "1 von 2 Teilen ist nicht");
        await cut.Find("dialog [name=anzahl]").ChangeAsync("0");
        cut.WaitForAssertion(() => Assert.Contains("ab 1", cut.Find("dialog [role=alert]").TextContent));
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();

        await cut.Find("[data-aktion=ausbuchen]").ClickAsync();
        Bedarf(1, "Alle Teile");
        await cut.Find("dialog [name=anzahl]").ChangeAsync("2");
        await cut.Find("dialog [name=variante]").ChangeAsync("V&1");
        Bedarf(2, "1 von 2 Teilen ist nicht");
        Assert.True(cut.Find("dialog [type=submit]").HasAttribute("disabled"));
        await cut.Find("dialog [name=anzahl]").ChangeAsync("1");
        Bedarf(2, "Alle Teile");
        Assert.Equal("2", cut.Find($"[name=entnahme-{a}-{ort1}]").GetAttribute("value"));
        await cut.Find("dialog [name=benutzer]").ChangeAsync("Max");
        await cut.Find($"[name=entnahme-{a}-{ort1}]").ChangeAsync("1");
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("eingetragen sind 1", cut.Find("dialog [role=alert]").TextContent));
        await cut.Find($"[name=entnahme-{a}-{ort2}]").ChangeAsync("1");
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Contains("2 Teile ausgebucht", cut.Find(".app-detail [role=status]").TextContent);
        });
        Assert.Equal([2m, 8m], (await _client.HolenAsync<TeilDetail>($"api/teile/{a}")).Bestaende.Select(x => x.Menge).Order());
        Assert.Empty((await _client.HolenAsync<TeilDetail>($"api/teile/{b}")).Bestaende);
    }

    [Fact]
    public async Task Liste_oeffnet_Dialog_und_zeigt_neuen_Satz()
    {
        var name = Name("Ort");
        var cut = Render<Lagerorte>();
        await cut.WaitForElement("[data-aktion=neu]").ClickAsync();
        await cut.WaitForElement("dialog [name=bezeichnung]").ChangeAsync(name);
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Contains(name, cut.Find("table").TextContent);
        });
    }

    [Theory]
    [InlineData(typeof(Teile))]
    [InlineData(typeof(Lagerorte))]
    [InlineData(typeof(StuecklisteKategorien))]
    [InlineData(typeof(Familien))]
    [InlineData(typeof(Merkmale))]
    [InlineData(typeof(Kataloge))]
    [InlineData(typeof(Einheiten))]
    [InlineData(typeof(Lieferanten))]
    [InlineData(typeof(LeistungKategorien))]
    [InlineData(typeof(Kunden))]
    public async Task Jede_Seite_oeffnet_ihren_Pflegedialog(Type seite)
    {
        var cut = Render(b => { b.OpenComponent(0, seite); b.CloseComponent(); });
        await cut.WaitForElement("[data-aktion=neu]").ClickAsync();
        cut.WaitForElement("dialog [name=bezeichnung]");
    }

    private static string[] Treffer(IRenderedComponent<Teile> cut) =>
        [.. cut.FindAll(".app-teile tbody tr").Select(z => z.Children[0].TextContent)];

    [Fact]
    public async Task Teile_nach_Merkmalen_der_Familie_filtern()
    {
        var farad = await FaradAsync();
        var kapazitaet = await _client.AnlegenAsync("api/merkmale", new MerkmalNeu(Name("Kap"), MerkmalTyp.Variabel, farad.Katalog, StandardEinheitId: farad.Mikro));
        var katalog = await _client.AnlegenAsync("api/kataloge", new StammEingabe(Name("Bauform")));
        var radial = await _client.AnlegenAsync($"api/kataloge/{katalog}/werte", new KatalogwertEingabe("radial"));
        var bauform = await _client.AnlegenAsync("api/merkmale", new MerkmalNeu(Name("Bauform"), MerkmalTyp.Attributiv, KatalogId: katalog));
        var frei = await MerkmalAsync();
        var familie = await FamilieAsync();
        foreach (var m in new[] { kapazitaet, bauform, frei })
            await _client.AendernAsync($"api/familien/{familie}/merkmale/{m}");
        var (klein, gross) = (Name("A"), Name("B"));
        var a = await _client.AnlegenAsync("api/teile", new TeilEingabe(klein, familie));
        var b = await _client.AnlegenAsync("api/teile", new TeilEingabe(gross, familie));
        await _client.AendernAsync($"api/teile/{a}/merkmale/{kapazitaet}", new MerkmalwertEingabe(Zahl: 1000, EinheitId: farad.Nano));
        await _client.AendernAsync($"api/teile/{b}/merkmale/{kapazitaet}", new MerkmalwertEingabe(Zahl: 47, EinheitId: farad.Mikro));
        await _client.AendernAsync($"api/teile/{b}/merkmale/{bauform}", new MerkmalwertEingabe(MerkmalWertId: radial));
        await _client.AendernAsync($"api/teile/{a}/merkmale/{frei}", new MerkmalwertEingabe(Zahl: 8));
        await _client.AendernAsync($"api/teile/{b}/merkmale/{frei}", new MerkmalwertEingabe(Text: "low ESR"));

        var cut = Render<Teile>();
        void Erwartet(params string[] namen) => cut.WaitForAssertion(() => Assert.Equal(namen, Treffer(cut)));
        cut.WaitForElement($"option[value='{familie}']");
        Assert.Empty(cut.FindAll(".app-filter"));
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForElement($"[name=von-{kapazitaet}]");
        Assert.Equal(farad.Mikro.ToString(), cut.Find($"[name=filter-einheit-{kapazitaet}]").GetAttribute("value"));
        Erwartet(klein, gross);

        await cut.Find($"[name=bis-{kapazitaet}]").ChangeAsync("1,5");
        Erwartet(klein);
        await cut.Find($"[name=bis-{kapazitaet}]").ChangeAsync("abc");
        Erwartet(klein, gross);
        Assert.Equal("true", cut.Find($"[name=bis-{kapazitaet}]").GetAttribute("aria-invalid"));
        await cut.Find("[data-aktion=filter-leeren]").ClickAsync();
        await cut.Find($"[name=filter-{bauform}]").ChangeAsync(radial.ToString());
        Erwartet(gross);
        await cut.Find("[data-aktion=filter-leeren]").ClickAsync();
        Erwartet(klein, gross);
        await cut.Find($"[name=filter-{frei}]").ChangeAsync("8");
        Erwartet(klein);
        await cut.Find($"[name=filter-{frei}]").ChangeAsync("esr");
        Erwartet(gross);

        var andere = await FamilieAsync();
        cut = Render<Teile>();
        cut.WaitForElement($"option[value='{andere}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        await cut.WaitForElement($"[name=filter-{bauform}]").ChangeAsync(radial.ToString());
        Erwartet(gross);
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(andere.ToString());
        cut.WaitForAssertion(() => Assert.Contains("keine Merkmale zum Filtern", cut.Markup));
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        Erwartet(klein, gross);
    }

    [Fact]
    public async Task Gewaehltes_Teil_zeigt_Lagerorte_Stuecklisten_und_Platzhalter()
    {
        var familie = await FamilieAsync();
        var (name, ort, liste) = (Name("Teil"), Name("Ort"), Name("SL"));
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(name, familie));
        var ortId = await _client.AnlegenAsync("api/lagerorte", new StammEingabe(ort));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ortId, Buchungsart.Zugang, 5, "test"));
        var listeId = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(liste));
        await _client.AnlegenAsync($"api/stuecklisten/{listeId}/positionen", new PositionEingabe(teil, 2, "C1"));

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Equal([name], Treffer(cut)));
        Assert.Empty(cut.FindAll(".app-detail"));
        await cut.Find(".app-teile tbody tr").ClickAsync();

        string Bereich(string b) => cut.WaitForElement($"[data-bereich={b}]").TextContent;
        Assert.Contains(ort, Bereich("lagerorte"));
        Assert.Contains(liste, Bereich("stuecklisten"));
        Assert.Contains("Noch keine Bestelloption", Bereich("bestellung"));
        Assert.Contains("Noch keine Bilder", Bereich("dokumente"));

        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync((await FamilieAsync()).ToString());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".app-detail")));
    }

    [Fact]
    public async Task Teil_ein_und_ausbuchen()
    {
        var familie = await FamilieAsync();
        var (belegt, leer) = (Name("Ort"), Name("Ort"));
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("Teil"), familie));
        var belegtId = await _client.AnlegenAsync("api/lagerorte", new StammEingabe(belegt));
        var leerId = await _client.AnlegenAsync("api/lagerorte", new StammEingabe(leer));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, belegtId, Buchungsart.Zugang, 5, "test"));

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Single(Treffer(cut)));
        await cut.Find(".app-teile tbody tr").ClickAsync();
        cut.WaitForElement("[data-aktion=buchen]");

        async Task OeffnenAsync()
        {
            await cut.Find("[data-aktion=buchen]").ClickAsync();
            cut.WaitForElement("dialog [name=lagerort]");
        }
        string? Gewaehlt() => cut.FindAll("dialog [name=lagerort]")[0].GetAttribute("value");
        string[] Orte() => [.. cut.FindAll("dialog [name=lagerort] option").Select(o => o.GetAttribute("value")!)];
        async Task BuchenAsync(string menge)
        {
            await cut.Find("dialog [name=menge]").ChangeAsync(menge);
            await cut.Find("dialog form").SubmitAsync();
        }
        void Bestand(string erwartet) => cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Equal(erwartet, cut.Find(".app-teile tbody tr").Children[3].TextContent);
        });

        // Ohne gewählten Lagerort muss einer ausgewählt werden.
        await OeffnenAsync();
        Assert.True(string.IsNullOrEmpty(Gewaehlt()));
        await cut.Find("dialog [name=benutzer]").ChangeAsync("Erika");
        await BuchenAsync("3");
        cut.WaitForAssertion(() => Assert.Contains("Lagerort wählen", cut.Find("dialog [role=alert]").TextContent));
        await cut.Find("dialog [name=nur-leere]").ChangeAsync(true);
        Assert.Contains(leerId.ToString(), Orte());
        Assert.DoesNotContain(belegtId.ToString(), Orte());
        await cut.Find("dialog [name=lagerort]").ChangeAsync(leerId.ToString());
        await BuchenAsync("3");
        Bestand("8");
        Assert.Equal(2, cut.FindAll("[data-bereich=lagerorte] tbody tr").Count);

        // Gewählter Lagerort und Benutzer sind vorbelegt. Zu viel ausbuchen lehnt der Service ab.
        await cut.FindAll("[data-bereich=lagerorte] tbody tr").Single(z => z.TextContent.Contains(belegt)).ClickAsync();
        await OeffnenAsync();
        Assert.Equal(belegtId.ToString(), Gewaehlt());
        Assert.Equal("Erika", cut.Find("dialog [name=benutzer]").GetAttribute("value"));
        await cut.Find("dialog [name=abgang]").ClickAsync();
        Assert.Equal(belegtId.ToString(), Gewaehlt());
        Assert.Equal(3, Orte().Length);
        await BuchenAsync("6");
        cut.WaitForAssertion(() => Assert.Contains("reicht nicht aus", cut.Find("dialog [role=alert]").TextContent));
        await BuchenAsync("5");
        Bestand("3");
        Assert.DoesNotContain(belegt, cut.Find("[data-bereich=lagerorte]").TextContent);

        // Der geleerte Lagerort ist nicht mehr vorbelegt.
        await OeffnenAsync();
        Assert.True(string.IsNullOrEmpty(Gewaehlt()));
        Assert.Equal("Erika", (await _client.HolenAsync<List<BuchungDto>>($"api/buchungen?teilId={teil}"))[0].Benutzer);
    }

    [Fact]
    public async Task Quicktipp_zeigt_Merkmale_beim_Ueberfahren()
    {
        var farad = await FaradAsync();
        var merkmal = await MerkmalAsync(farad.Katalog);
        var familie = await FamilieAsync();
        await _client.AendernAsync($"api/familien/{familie}/merkmale/{merkmal}");
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("A"), familie));
        await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("B"), familie));
        await _client.AendernAsync($"api/teile/{teil}/merkmale/{merkmal}", new MerkmalwertEingabe(Zahl: 4.7m, EinheitId: farad.Mikro));

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Equal(2, Treffer(cut).Length));
        Task MausAsync(int zeile, string ereignis) => cut.FindAll(".app-teile tbody tr")[zeile].TriggerEventAsync(ereignis, new MouseEventArgs());

        await MausAsync(0, "onmouseenter");
        Assert.Equal("4,7 µF", cut.WaitForElement("[role=tooltip] dd").TextContent);
        await MausAsync(0, "onmouseleave");
        Assert.Empty(cut.FindAll("[role=tooltip]"));
        // Nur kurz überfahren zeigt nichts von der ersten Zeile.
        var kurz = MausAsync(0, "onmouseenter");
        await MausAsync(0, "onmouseleave");
        await MausAsync(1, "onmouseenter");
        await kurz;
        cut.WaitForAssertion(() => Assert.Contains("Keine Merkmale hinterlegt", cut.Find("[role=tooltip]").TextContent));
    }

    [Fact]
    public async Task Bestelloption_am_Teil_anlegen_aendern_und_entfernen()
    {
        var familie = await FamilieAsync();
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("Teil"), familie));
        var lieferant = await _client.AnlegenAsync("api/lieferanten", new LieferantEingabe(Name("L")));
        async Task<List<TeilLieferantZeile>> Optionen() => (await _client.HolenAsync<TeilDetail>($"api/teile/{teil}")).Lieferanten;

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Single(Treffer(cut)));
        await cut.Find(".app-teile tbody tr").ClickAsync();
        cut.WaitForElement("[data-aktion=option-neu]");
        Assert.True(cut.Find("[data-aktion=option-aendern]").HasAttribute("disabled"));
        void Erwartet(string text) => cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Contains(text, cut.Find("[data-bereich=bestellung]").TextContent);
        });

        await cut.Find("[data-aktion=option-neu]").ClickAsync();
        await cut.WaitForElement("dialog [name=lieferant]").ChangeAsync(lieferant.ToString());
        await cut.Find("dialog [name=artikelnummer]").ChangeAsync("Y3754");
        await cut.Find("dialog [name=preis]").ChangeAsync("7.05");
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("7,05 €");

        await cut.Find("[data-bereich=bestellung] tbody tr").ClickAsync();
        await cut.Find("[data-aktion=option-aendern]").ClickAsync();
        Assert.Equal("Y3754", cut.WaitForElement("dialog [name=artikelnummer]").GetAttribute("value"));
        Assert.Equal("7.05", cut.Find("dialog [name=preis]").GetAttribute("value"));
        await cut.Find("dialog [name=preis]").ChangeAsync("8.10");
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("8,10 €");
        Assert.Equal(8.10m, Assert.Single(await Optionen()).Einzelpreis);

        // Nach dem Ändern bleibt die Zeile gewählt. Entfernt wird erst nach der Rückfrage.
        await cut.Find("[data-aktion=option-entfernen]").ClickAsync();
        await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
        Erwartet("8,10 €");
        await cut.Find("[data-aktion=option-entfernen]").ClickAsync();
        await cut.WaitForElement("dialog form").SubmitAsync();
        Erwartet("Noch keine Bestelloption");
        Assert.Empty(await Optionen());
        Assert.True(cut.Find("[data-aktion=option-entfernen]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Teil_einer_Stueckliste_zuordnen_aendern_und_entfernen()
    {
        var familie = await FamilieAsync();
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("Teil"), familie));
        var name = Name("SL");
        var liste = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(name));
        Task<List<PositionDto>> Positionen() => _client.HolenAsync<List<PositionDto>>($"api/stuecklisten/{liste}/positionen");

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Single(Treffer(cut)));
        await cut.Find(".app-teile tbody tr").ClickAsync();
        cut.WaitForElement("[data-aktion=zuordnung-neu]");
        Assert.True(cut.Find("[data-aktion=zuordnung-aendern]").HasAttribute("disabled"));
        void Erwartet(string text) => cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Contains(text, cut.Find("[data-bereich=stuecklisten]").TextContent);
        });

        await cut.Find("[data-aktion=zuordnung-neu]").ClickAsync();
        await cut.WaitForElement("dialog [name=stueckliste]").ChangeAsync(liste.ToString());
        await cut.Find("dialog [name=menge]").ChangeAsync("2");
        await cut.Find("dialog [name=position]").ChangeAsync("C1");
        await cut.Find("dialog form").SubmitAsync();
        Erwartet(name);

        await cut.Find("[data-bereich=stuecklisten] tbody tr").ClickAsync();
        await cut.Find("[data-aktion=zuordnung-aendern]").ClickAsync();
        Assert.True(cut.WaitForElement("dialog [name=stueckliste]").HasAttribute("disabled"));
        Assert.Equal("2", cut.Find("dialog [name=menge]").GetAttribute("value"));
        await cut.Find("dialog [name=menge]").ChangeAsync("0");
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("größer als 0", cut.Find("dialog [role=alert]").TextContent));
        await cut.Find("dialog [name=menge]").ChangeAsync("3");
        await cut.Find("dialog [name=position]").ChangeAsync("C7");
        await cut.Find("dialog [name=variante]").ChangeAsync("Kein Ausgang");
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("C7");
        var pos = Assert.Single(await Positionen());
        Assert.Equal((teil, 3m, "C7", "Kein Ausgang"), (pos.TeilId, pos.Menge, pos.Position, pos.Variante));

        await cut.Find("[data-aktion=zuordnung-entfernen]").ClickAsync();
        Assert.Contains(name, cut.WaitForElement("dialog").TextContent);
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("In keiner Stückliste");
        Assert.Empty(await Positionen());
    }

    [Fact]
    public async Task Bilder_und_Dokumente_am_Teil_pflegen()
    {
        JSInterop.SetupModule(_ => true);
        var familie = await FamilieAsync();
        await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("Teil"), familie));
        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Single(Treffer(cut)));
        await cut.Find(".app-teile tbody tr").ClickAsync();
        cut.WaitForElement("[data-aktion=dokument-neu]");
        Assert.Empty(cut.FindAll(".app-hauptbild"));

        async Task HochladenAsync(string datei, byte[] inhalt)
        {
            await cut.Find("[data-aktion=dokument-neu]").ClickAsync();
            cut.WaitForElement("dialog input[type=file]");
            cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(inhalt, datei));
            await cut.Find("dialog form").SubmitAsync();
        }
        void Erwartet(string text) => cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll("dialog"));
            Assert.Contains(text, cut.Find("[data-bereich=dokumente]").TextContent);
        });

        byte[] png = [0x89, .. "PNG"u8];
        await HochladenAsync("vorne.png", png);
        Erwartet("vorne");
        await HochladenAsync("hinten.png", png);
        Erwartet("hinten");
        string Hauptbild() => cut.Find(".app-hauptbild img").GetAttribute("alt")!;
        Assert.Equal("vorne", Hauptbild());
        await cut.FindAll("[data-bereich=dokumente] tbody tr").Single(z => z.TextContent.Contains("hinten")).ClickAsync();
        Assert.Equal("hinten", Hauptbild());

        await cut.Find("[name=pdfs]").ClickAsync();
        Assert.True(cut.Find("[data-aktion=dokument-aendern]").HasAttribute("disabled"));
        await HochladenAsync("blatt.pdf", png);
        cut.WaitForAssertion(() => Assert.Contains("kein PDF", cut.Find("dialog [role=alert]").TextContent));
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
        await HochladenAsync("blatt.pdf", [.. "%PDF-1.7"u8]);
        Erwartet("Dokumente (1)");
        Assert.Equal("_blank", cut.Find("[data-bereich=dokumente] tbody a").GetAttribute("target"));

        await cut.Find("[data-bereich=dokumente] tbody tr").ClickAsync();
        await cut.Find("[data-aktion=dokument-aendern]").ClickAsync();
        await cut.WaitForElement("dialog [name=name]").ChangeAsync("Datenblatt");
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("Datenblatt");
        await cut.Find("[data-aktion=dokument-entfernen]").ClickAsync();
        await cut.WaitForElement("dialog form").SubmitAsync();
        Erwartet("Noch keine Dokumente");
        Assert.Equal("hinten", Hauptbild());
    }

    private static string[] OffeneGruppen(IRenderedComponent<Register> cut) =>
        [.. cut.FindAll("button[aria-expanded=true]").Select(b => b.TextContent.Trim())];

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("TEST", true)]
    public void Navigation_zeigt_die_Instanz_in_der_Titelzeile(string? instanz, bool sichtbar)
    {
        _konfiguration["Instanz"] = instanz;
        Assert.Equal(sichtbar ? ["TEST"] : [], Render<MainLayout>().FindAll("header .app-instanz").Select(e => e.TextContent));

        var titel = Render<Components.Seitentitel>(p => p.Add(x => x.Text, "Teile")).FindComponent<PageTitle>();
        Assert.Equal(sichtbar ? "TEST · Teile – ngBVA" : "Teile – ngBVA", Render(titel.Instance.ChildContent!).Markup);
    }

    [Fact]
    public void Navigation_fuehrt_zu_allen_Seiten()
    {
        var links = Render<MainLayout>().FindAll("nav a").Select(a => "/" + a.GetAttribute("href")).ToList();
        var seiten = typeof(MainLayout).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes(typeof(RouteAttribute), false)).Select(r => ((RouteAttribute)r).Template);
        Assert.Equal(seiten.Order(), links.Order());
        Assert.Equal(10, links.Count(l => l.StartsWith("/stammdaten/")));
        Assert.Contains("/lagerorte", links);
        Assert.Contains("/leistungen", links);
    }

    [Fact]
    public async Task Register_haelt_hoechstens_eine_Gruppe_offen()
    {
        var cut = Render<Register>();
        Assert.Equal(["Teile"], OffeneGruppen(cut));
        await cut.Find("[aria-controls=register-stammdaten]").ClickAsync();
        Assert.Equal(["Stammdaten"], OffeneGruppen(cut));
        await cut.Find("[aria-controls=register-stammdaten]").ClickAsync();
        Assert.Empty(OffeneGruppen(cut));
    }

    [Fact]
    public void Register_oeffnet_die_Gruppe_der_aktuellen_Seite()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("stammdaten/merkmale");
        var cut = Render<Register>();
        Assert.Equal(["Stammdaten"], OffeneGruppen(cut));
        navigation.NavigateTo("auftraege");
        cut.WaitForAssertion(() => Assert.Equal(["Auftrag"], OffeneGruppen(cut)));
    }

    [Fact]
    public async Task Lagerorte_nach_Belegung_filtern_und_eingebuchte_Teile_zeigen()
    {
        var praefix = Name("Ort");
        var familie = await FamilieAsync();
        var (nameA, nameB) = (Name("TeilA"), Name("TeilB"));
        var a = await _client.AnlegenAsync("api/teile", new TeilEingabe(nameA, familie));
        var b = await _client.AnlegenAsync("api/teile", new TeilEingabe(nameB, familie));
        Task<int> Ort(string name) => _client.AnlegenAsync("api/lagerorte", new StammEingabe($"{praefix}-{name}"));
        Task Zugang(int teil, int ort, decimal menge) =>
            _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ort, Buchungsart.Zugang, menge, "test"));
        await Ort("leer");
        var (einfach, mehrfach) = (await Ort("einfach"), await Ort("mehrfach"));
        await Zugang(a, einfach, 7);
        await Zugang(a, mehrfach, 1);
        await Zugang(b, mehrfach, 5);

        var cut = Render<Lagerorte>();
        await cut.WaitForElement("input[type=search]").InputAsync(praefix);
        string[] Orte() => [.. cut.FindAll(".app-teile tbody tr").Select(z => z.Children[0].TextContent[(praefix.Length + 1)..])];
        Task Haken(string name, bool an) => cut.Find($"input[name={name}]").ChangeAsync(an);
        Task Waehlen(string ort) => cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains($"{praefix}-{ort}")).ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(["einfach", "leer", "mehrfach"], Orte()));

        await Haken("nur-leere", true);
        Assert.Equal(["leer"], Orte());
        await Haken("nur-belegte", true);
        Assert.Equal(["einfach", "mehrfach"], Orte());
        Assert.False(cut.Find("input[name=nur-leere]").HasAttribute("checked"));
        await Haken("nur-mehrfache", true);
        Assert.Equal(["mehrfach"], Orte());
        await Haken("nur-mehrfache", false);
        Assert.Equal(["einfach", "leer", "mehrfach"], Orte());

        Assert.Empty(cut.FindAll(".app-detail"));
        await Waehlen("mehrfach");
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".app-detail tbody tr").Count));
        await Waehlen("einfach");
        cut.WaitForAssertion(() =>
        {
            var zeile = Assert.Single(cut.FindAll(".app-detail tbody tr"));
            Assert.Contains(nameA, zeile.TextContent);
            Assert.Equal("7", zeile.Children[^1].TextContent);
        });
        await Waehlen("leer");
        cut.WaitForAssertion(() => Assert.Contains("Keine Teile eingebucht", cut.Find(".app-detail").TextContent));

        // Ein ausgefilterter Lagerort bleibt nicht mit seinen Teilen stehen.
        await Haken("nur-belegte", true);
        Assert.Empty(cut.FindAll(".app-detail"));
    }

    [Fact]
    public async Task Teile_sortieren_und_Spalten_ausblenden()
    {
        var familie = await FamilieAsync();
        var (a, b, ort) = (Name("A"), Name("B"), Name("Ort"));
        await _client.AnlegenAsync("api/teile", new TeilEingabe(a, familie));
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(b, familie));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, await _client.AnlegenAsync("api/lagerorte", new StammEingabe(ort)), Buchungsart.Zugang, 5, "test"));
        // Der Browser hat sich eine ausgeblendete und eine inzwischen unbekannte Spalte gemerkt.
        JSInterop.Setup<string?>("localStorage.getItem", "spalten-teile").SetResult("MaxBestand,Entfernt");

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Equal([a, b], Treffer(cut)));
        Task Kopf(string titel) => cut.FindAll(".app-teile th .app-sortieren").Single(k => k.TextContent.StartsWith(titel)).ClickAsync();
        string[] Koepfe() => [.. cut.FindAll(".app-teile th .app-sortieren").Select(k => k.FirstChild!.TextContent)];
        Assert.Equal(["Teil", "Beschreibung", "Teile-Familie", "Bestand", "min. Bestand", "Mangel", "Letzte Buchung", "Letzter Lagerort"], Koepfe());
        var zeile = cut.FindAll(".app-teile tbody tr")[1];
        Assert.Equal(ort, zeile.Children[7].TextContent.Trim());
        Assert.NotNull(zeile.Children[7].QuerySelector(".app-zugang [aria-label=Eingebucht]"));
        Assert.StartsWith(ort, zeile.Children[7].InnerHtml.Trim());
        Assert.Empty(cut.FindAll(".app-teile tbody tr")[0].QuerySelectorAll(".app-buchungsart"));
        Assert.Matches(@"^\d\d\.\d\d\.\d{4} \d\d:\d\d$", zeile.Children[6].TextContent);

        // Leere Werte bleiben in beiden Richtungen am Ende.
        await Kopf("Letzte Buchung");
        cut.WaitForAssertion(() => Assert.Equal([b, a], Treffer(cut)));
        Assert.Equal("ascending", cut.Find(".app-teile th[aria-sort]").GetAttribute("aria-sort"));
        await Kopf("Bestand");
        cut.WaitForAssertion(() => Assert.Equal([a, b], Treffer(cut)));
        await Kopf("Bestand");
        cut.WaitForAssertion(() => Assert.Equal([b, a], Treffer(cut)));

        // Die Auswahl gehört zur Tabelle, nicht neben „Neues Teil“.
        Assert.NotNull(cut.Find(".app-teile thead th.app-aktion [popovertarget=spalten-teile]"));
        Assert.Empty(cut.FindAll(".es-toolbar .app-spaltenknopf"));
        await cut.Find("input[name=spalte-Mangel]").ChangeAsync(false);
        await cut.Find("input[name=spalte-MaxBestand]").ChangeAsync(true);
        Assert.Contains("max. Bestand", Koepfe());
        Assert.DoesNotContain("Mangel", Koepfe());
        Assert.Equal("Mangel", JSInterop.Invocations["localStorage.setItem"][^1].Arguments[1]);
    }

    [Fact]
    public async Task Stueckliste_laesst_sich_erst_mit_Teilen_drucken()
    {
        var name = Name("Druck");
        var id = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(name));
        async Task<AngleSharp.Dom.IElement> KnopfAsync()
        {
            var satz = (await ListeAsync<StuecklisteDto>("stuecklisten")).Single(x => x.Id == id);
            var cut = Render<StuecklisteAnsicht>(p => p.Add(x => x.Satz, satz).Add(x => x.Kategorien, []));
            cut.WaitForElement("[data-bereich=positionen]");
            return cut.Find("[data-aktion=drucken]");
        }
        Assert.True((await KnopfAsync()).HasAttribute("disabled"));

        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("T"), await FamilieAsync()));
        await _client.AnlegenAsync($"api/stuecklisten/{id}/positionen", new PositionEingabe(teil, 1));
        var knopf = await KnopfAsync();
        Assert.Equal(("druck/stuecklisten/" + id, "_blank"), (knopf.GetAttribute("href"), knopf.GetAttribute("target")));
    }

    [Fact]
    public async Task Drucklayout_anlegen_und_mit_Logo_aendern()
    {
        var name = Name("Layout");
        var cut = Oeffnen<DrucklayoutDialog>();
        Assert.Empty(cut.FindAll("[data-aktion=vorschau]"));
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=fuss-links]").ChangeAsync("{Firma}");
        await SpeichernAsync(cut, erfolgreich: false);
        Assert.Contains("{Firma}", cut.Find("[role=alert]").TextContent);
        await cut.Find("[name=fuss-links]").ChangeAsync("E&S GmbH");
        await cut.Find("[name=kopf-erste-seite]").ChangeAsync(true);
        await SpeichernAsync(cut);

        async Task<DrucklayoutDto> SatzAsync() => (await ListeAsync<DrucklayoutDto>("drucklayouts")).Single(x => x.Bezeichnung == name);
        var satz = await SatzAsync();
        Assert.Equal((DruckDokument.Stueckliste, "{Titel}", "E&S GmbH", null), (satz.Dokument, satz.KopfMitte, satz.FussLinks, satz.LogoId));

        var aendern = Oeffnen<DrucklayoutDialog>(satz);
        Assert.Empty(aendern.FindAll("[name=dokument]"));
        Assert.True(satz.KopfErsteSeiteKz);
        Assert.True(aendern.Find("[name=kopf-erste-seite]").HasAttribute("checked"));
        Assert.Equal($"druck/drucklayouts/{satz.Id}", aendern.Find("[data-aktion=vorschau]").GetAttribute("href"));
        aendern.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([0x89, .. "PNG-Testbild"u8], "logo.png"));
        await SpeichernAsync(aendern);
        satz = await SatzAsync();
        Assert.NotNull(satz.LogoId);

        var entfernen = Oeffnen<DrucklayoutDialog>(satz);
        await entfernen.Find("[name=logo-entfernen]").ChangeAsync(true);
        await SpeichernAsync(entfernen);
        Assert.Null((await SatzAsync()).LogoId);

        // Der Standard gilt immer und hat deshalb kein Aktiv-Feld.
        var standard = (await ListeAsync<DrucklayoutDto>("drucklayouts")).Single(x => x.Dokument is null);
        Assert.Empty(Oeffnen<DrucklayoutDialog>(standard).FindAll("[name=aktiv]"));
    }

    [Fact]
    public async Task Stuecklistenkategorie_unter_einer_anderen_anlegen_und_loesen()
    {
        var name = Name("SMT");
        var oben = await _client.AnlegenAsync("api/stuecklistenkategorien", new StuecklisteKategorieEingabe(Name("Oben")));
        var cut = Oeffnen<StuecklisteKategorieDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=parent]").ChangeAsync(oben.ToString());
        await SpeichernAsync(cut);
        async Task<StuecklisteKategorieDto> SatzAsync() => (await ListeAsync<StuecklisteKategorieDto>("stuecklistenkategorien")).Single(x => x.Bezeichnung == name);
        var satz = await SatzAsync();
        Assert.Equal(oben, satz.ParentId);
        var seite = Render<StuecklisteKategorien>();
        seite.WaitForAssertion(() => Assert.Contains("\u00A0" + name, seite.Find("table").TextContent));

        var aendern = Oeffnen<StuecklisteKategorieDialog>(satz);
        Assert.Empty(aendern.FindAll($"[name=parent] option[value='{satz.Id}']"));
        Assert.Equal(oben.ToString(), aendern.Find("[name=parent]").GetAttribute("value"));
        await aendern.Find("[name=parent]").ChangeAsync("");
        await SpeichernAsync(aendern);
        Assert.Null((await SatzAsync()).ParentId);
    }

    [Fact]
    public async Task Leistungskategorie_zeigt_die_geerbte_Leistungsart()
    {
        var name = Name("SMT");
        var cut = Oeffnen<LeistungKategorieDialog>();
        Assert.NotNull(cut.Find("[name=leistungsart]"));
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=parent]").ChangeAsync("2");
        Assert.Empty(cut.FindAll("[name=leistungsart]"));
        Assert.Contains("Produkt", cut.Find("[data-bereich=geerbt]").TextContent);
        await SpeichernAsync(cut);
        var satz = (await ListeAsync<LeistungKategorieDto>("leistungskategorien")).Single(x => x.Bezeichnung == name);
        Assert.Equal((2, Leistungsart.Produkt), (satz.ParentId, satz.Leistungsart));

        var aendern = Oeffnen<LeistungKategorieDialog>(satz);
        Assert.Empty(aendern.FindAll($"[name=parent] option[value='{satz.Id}']"));
        await aendern.Find("[name=parent]").ChangeAsync("");
        await aendern.Find("[name=leistungsart]").ChangeAsync("Dienstleistung");
        await SpeichernAsync(aendern);
        Assert.Equal(Leistungsart.Dienstleistung, (await ListeAsync<LeistungKategorieDto>("leistungskategorien")).Single(x => x.Id == satz.Id).Leistungsart);
    }

    private static bool SpeichernFrei<T>(IRenderedComponent<T> cut) where T : IComponent => !cut.Find("[data-aktion=speichern]").HasAttribute("disabled");

    /// <summary>Der Knopf ist erst nach einer Änderung frei und nach dem Zurücknehmen oder Speichern wieder gesperrt.</summary>
    private static async Task SpeichernFolgtAenderungAsync<T>(IRenderedComponent<T> cut, string feld, string wert, string formular) where T : IComponent
    {
        cut.WaitForAssertion(() => Assert.False(SpeichernFrei(cut)));
        // Schon beim Tippen, nicht erst beim Verlassen des Feldes.
        await cut.Find(feld).InputAsync(wert);
        // Beim Laden ist der Knopf ebenfalls gesperrt.
        cut.WaitForAssertion(() => Assert.True(SpeichernFrei(cut)));
        Assert.Contains("es-button-primary", cut.Find("[data-aktion=speichern]").ClassName);
        await cut.Find(feld).ChangeAsync(wert);
        Assert.True(SpeichernFrei(cut));
        await cut.Find(feld).ChangeAsync("");
        await cut.Find(feld).TriggerEventAsync("onfocusout", new FocusEventArgs());
        Assert.False(SpeichernFrei(cut));
        // Speichern mit Enter: Das Feld wird dabei nicht verlassen.
        await cut.Find(feld).InputAsync(wert);
        await cut.Find(feld).ChangeAsync(wert);
        await cut.Find(formular).SubmitAsync();
        cut.WaitForAssertion(() => Assert.False(SpeichernFrei(cut)));
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task Speichern_ist_nur_nach_einer_Aenderung_moeglich()
    {
        var leistungId = await _client.AnlegenAsync("api/leistungen", new LeistungEingabe(Name("L"), 1, 195, Kuerzel: "8AT16"));
        var leistung = (await ListeAsync<LeistungDto>("leistungen")).Single(x => x.Id == leistungId);
        var kategorien = await ListeAsync<LeistungKategorieDto>("leistungskategorien");
        var ansicht = Render<LeistungAnsicht>(p => p.Add(x => x.Satz, leistung).Add(x => x.Kategorien, kategorien).Add(x => x.Stuecklisten, []));
        await SpeichernFolgtAenderungAsync(ansicht, "[name=rechnungstext]", "Text", "[data-bereich=leistung]");
        // Ein abgelehntes Speichern lässt den Knopf frei.
        await ansicht.Find("[name=kuerzel]").ChangeAsync("Ä");
        await ansicht.Find("[data-bereich=leistung]").SubmitAsync();
        ansicht.WaitForElement("[role=alert]");
        Assert.True(SpeichernFrei(ansicht));
        // Ein neuer Satz lässt sich immer anlegen.
        Assert.True(SpeichernFrei(Render<LeistungAnsicht>(p => p.Add(x => x.Kategorien, kategorien).Add(x => x.Stuecklisten, []))));

        var listeId = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(Name("SL")));
        var stueckliste = (await ListeAsync<StuecklisteDto>("stuecklisten")).Single(x => x.Id == listeId);
        await SpeichernFolgtAenderungAsync(Render<StuecklisteAnsicht>(p => p.Add(x => x.Satz, stueckliste).Add(x => x.Kategorien, [])), "[name=beschreibung]", "Text", "[data-bereich=kopf]");

        var kunde = await _client.AnlegenAsync("api/kunden", new KundeEingabe(Name("Kunde"), new(Kuerzel(), Rechnungsverfahren: Rechnungsverfahren.Papier)));
        var auftragId = await _client.AnlegenAsync("api/auftraege", new AuftragEingabe(kunde));
        var pos = await _client.AnlegenAsync($"api/auftraege/{auftragId}/positionen", new AuftragPosEingabe(leistungId, 1));
        var auftrag = (await ListeAsync<AuftragDto>("auftraege")).Single(x => x.Id == auftragId);
        var kopf = Render<AuftragAnsicht>(p => p.Add(x => x.Satz, auftrag));
        await SpeichernFolgtAenderungAsync(kopf, "[name=bemerkung]", "Text", "[data-bereich=kopf]");
        // Der Status zählt auch, die Eingabezeile der Positionen hat ihren eigenen Knopf.
        await kopf.Find("[name=menge]").ChangeAsync("7");
        Assert.False(SpeichernFrei(kopf));
        await kopf.Find("[name=status]").ChangeAsync("InArbeit");
        Assert.True(SpeichernFrei(kopf));
        await kopf.Find("[name=status]").ChangeAsync("Beauftragt");
        Assert.False(SpeichernFrei(kopf));

        var id = (await _client.EingangAsync(auftragId, new([new(pos)], [], "test"))).NeueIds[0];
        var satz = (await ListeAsync<LebenslaufDto>("lebenslaeufe")).Single(x => x.Id == id);
        var lebenslauf = Render<LebenslaufAnsicht>(p => p.Add(x => x.Satz, satz));
        await SpeichernFolgtAenderungAsync(lebenslauf, "[name=seriennummer]", "SN 1", "form");
        await SpeichernFolgtAenderungAsync(lebenslauf, "[name^=fehler-]", "LED aus", "form");
    }

    [Fact]
    public async Task Leistung_anlegen_filtern_aendern_und_Preisliste_waehlen()
    {
        var (name, fremd) = (Name("8AT16"), Name("Akku"));
        var smt = await _client.AnlegenAsync("api/leistungskategorien", new LeistungKategorieEingabe(Name("SMT"), 1));
        var liste = await _client.AnlegenAsync("api/stuecklisten", new StuecklisteEingabe(Name("SL")));
        await _client.AnlegenAsync("api/leistungen", new LeistungEingabe(fremd, 2, 28));
        var cut = Render<Leistungen>();
        string[] Zeilen() => [.. cut.FindAll(".app-teile tbody tr").Select(z => z.Children[1].TextContent)];
        cut.WaitForElement($"[name=kategorie-filter] option[value='{smt}']");

        // Der Filter belegt die Kategorie vor und schließt Unterkategorien ein.
        await cut.Find("[name=kategorie-filter]").ChangeAsync(smt.ToString());
        await cut.Find("[data-aktion=neu]").ClickAsync();
        Assert.Equal(smt.ToString(), cut.Find("[name=kategorie]").GetAttribute("value"));
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=preis]").ChangeAsync("1195.5");
        await cut.Find("[name=reihenfolge]").ChangeAsync("10");
        await cut.Find("[name=kuerzel]").ChangeAsync("8at16");
        await cut.Find("[name=reparaturtext]").ChangeAsync("Optokoppler getauscht");
        await cut.Find("[name=stueckliste]").ChangeAsync(liste.ToString());
        await cut.Find("[data-bereich=leistung]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains(name, cut.Find(".app-detail h2").TextContent));
        var satz = (await ListeAsync<LeistungDto>("leistungen")).Single(x => x.Bezeichnung == name);
        Assert.Equal((smt, 1195.5m, 10, "Optokoppler getauscht", liste), (satz.KategorieId, satz.Preis, satz.Reihenfolge, satz.ReparaturText, satz.StuecklisteId));
        Assert.Equal("8AT16", satz.Kuerzel);
        Assert.Contains("1.195,50\u00A0€", cut.Find(".app-teile tbody").TextContent);
        Assert.Contains(fremd, Zeilen());
        await cut.Find("[name=kategorie-filter]").ChangeAsync("1");
        Assert.Contains(name, Zeilen());
        Assert.DoesNotContain(fremd, Zeilen());

        await cut.Find("[data-aktion=preisliste]").ClickAsync();
        Assert.Equal("druck/preisliste?kategorieId=1", cut.Find("[data-aktion=preisliste-oeffnen]").GetAttribute("href"));
        await cut.Find("[name=preisliste-kategorie]").ChangeAsync("");
        Assert.Equal("druck/preisliste", cut.Find("[data-aktion=preisliste-oeffnen]").GetAttribute("href"));
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
        Assert.Empty(cut.FindAll("dialog"));

        // Unpassende Felder bleiben sichtbar, bis sie geleert sind.
        await cut.Find("[name=kategorie-filter]").ChangeAsync("");
        await cut.Find("[name=kategorie]").ChangeAsync("3");
        await cut.Find("[data-bereich=leistung]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("keinen Reparatur-Text", cut.Find("[role=alert]").TextContent));
        await cut.Find("[name=reparaturtext]").ChangeAsync("");
        await cut.Find("[name=kuerzel]").ChangeAsync("");
        await cut.Find("[name=stueckliste]").ChangeAsync("");
        Assert.Empty(cut.FindAll("[name=reparaturtext], [name=stueckliste], [name=kuerzel]"));
        await cut.Find("[data-bereich=leistung]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Gespeichert", cut.Find("[role=status]").TextContent));
        Assert.Equal(3, (await ListeAsync<LeistungDto>("leistungen")).Single(x => x.Bezeichnung == name).KategorieId);
    }

    [Fact]
    public async Task Letzter_Lagerort_zeigt_einen_Abgang()
    {
        var familie = await FamilieAsync();
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("T"), familie));
        var ort = await _client.AnlegenAsync("api/lagerorte", new StammEingabe(Name("Ort")));
        foreach (var art in new[] { Buchungsart.Zugang, Buchungsart.Abgang })
            await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ort, art, 5, "test"));

        var cut = Render<Teile>();
        cut.WaitForElement($"option[value='{familie}']");
        await cut.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        cut.WaitForAssertion(() => Assert.Single(Treffer(cut)));
        Assert.NotNull(cut.Find(".app-teile tbody .app-abgang [aria-label=Ausgebucht]"));
        Assert.Empty(cut.FindAll(".app-teile tbody .app-zugang"));
    }

    [Fact]
    public async Task Buchungen_eines_Teils_ansehen_und_filtern()
    {
        var name = Name("T");
        var (familie, ort) = (await FamilieAsync(), Name("Ort"));
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(name, familie));
        var ortId = await _client.AnlegenAsync("api/lagerorte", new StammEingabe(ort));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ortId, Buchungsart.Zugang, 5, "test", "geliefert"));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ortId, Buchungsart.Abgang, 2, "test", "verbaut"));
        var anderes = await _client.AnlegenAsync("api/teile", new TeilEingabe(Name("Anderes"), familie));
        await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(anderes, ortId, Buchungsart.Zugang, 7, "test", "fremd"));

        var teile = Render<Teile>();
        teile.WaitForElement($"option[value='{familie}']");
        await teile.Find("[aria-label=Teile-Familie]").ChangeAsync(familie.ToString());
        teile.WaitForAssertion(() => Assert.Equal(2, Treffer(teile).Length));
        await teile.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(name)).ClickAsync();
        var ziel = teile.WaitForElement("[data-aktion=historie]").GetAttribute("href")!;

        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(ziel);
        var cut = Render<Buchungen>();
        void Erwartet(params string[] bemerkungen) =>
            cut.WaitForAssertion(() => Assert.Equal(bemerkungen, cut.FindAll("tbody tr").Select(z => z.Children[6].TextContent)));
        Erwartet("verbaut", "geliefert");
        Assert.Contains(name, cut.Find("[data-bereich=teil]").TextContent);
        var zeile = cut.Find("tbody tr");
        Assert.Matches(@"^\d\d\.\d\d\.\d{4} \d\d:\d\d$", zeile.Children[0].TextContent);
        Assert.Equal([name, ort, "2"], new[] { 1, 2, 4 }.Select(i => zeile.Children[i].TextContent));
        Assert.NotNull(zeile.QuerySelector(".app-abgang"));

        await cut.Find("[name=art]").ChangeAsync("Zugang");
        Erwartet("geliefert");
        await cut.Find("[name=art]").ChangeAsync("");
        Erwartet("verbaut", "geliefert");

        // Der letzte Tag zählt mit.
        var heute = DateOnly.ParseExact(Zeit.Anzeigen(DateTime.UtcNow)[..10], "dd.MM.yyyy");
        await cut.Find("[name=von]").ChangeAsync(heute.AddDays(-1).ToString("yyyy-MM-dd"));
        await cut.Find("[name=bis]").ChangeAsync(heute.ToString("yyyy-MM-dd"));
        Erwartet("verbaut", "geliefert");
        await cut.Find("[name=bis]").ChangeAsync(heute.AddDays(-1).ToString("yyyy-MM-dd"));
        cut.WaitForAssertion(() => Assert.Contains("Keine Buchungen gefunden", cut.Markup));
        await cut.Find("[name=bis]").ChangeAsync("");

        // Ohne Teil in der Adresse erscheinen auch die anderen.
        navigation.NavigateTo("buchungen");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-bereich=teil]")));
        await cut.Find("input[type=search]").InputAsync(ort);
        Erwartet("fremd", "verbaut", "geliefert");
    }

    [Fact]
    public async Task Lagerorte_nach_letzter_Buchung_sortieren()
    {
        var praefix = Name("Ort");
        Task<int> Ort(string name) => _client.AnlegenAsync("api/lagerorte", new StammEingabe($"{praefix}-{name}"));
        await Ort("a");
        var (b, c) = (await Ort("b"), await Ort("c"));
        var name = Name("Teil");
        var teil = await _client.AnlegenAsync("api/teile", new TeilEingabe(name, await FamilieAsync()));
        foreach (var ort in new[] { c, b })
            await _client.AnlegenAsync("api/buchungen", new BuchungEingabe(teil, ort, Buchungsart.Zugang, 1, "test"));

        var cut = Render<Lagerorte>();
        await cut.WaitForElement("input[type=search]").InputAsync(praefix);
        string[] Orte() => [.. cut.FindAll(".app-teile tbody tr").Select(z => z.Children[0].TextContent[^1..])];
        Task Kopf() => cut.FindAll(".app-teile th .app-sortieren").Single(k => k.TextContent.StartsWith("Letzte Buchung")).ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(["a", "b", "c"], Orte()));
        Assert.Equal(name, cut.FindAll(".app-teile tbody tr")[1].Children[3].TextContent);
        await Kopf();
        Assert.Equal(["c", "b", "a"], Orte());
        await Kopf();
        Assert.Equal(["b", "c", "a"], Orte());
        await cut.Find("input[name='spalte-Letztes Teil']").ChangeAsync(false);
        Assert.DoesNotContain(name, cut.Find(".app-teile").TextContent);
    }

    /// <summary>Eindeutiges Kürzel, es darf nur aus Buchstaben bestehen.</summary>
    private static string Kuerzel() => string.Concat(Guid.NewGuid().ToString("N").Select(c => (char)(c <= '9' ? c - '0' + 'A' : c - 'a' + 'K')));

    [Fact]
    public async Task Kunde_und_Standort_mit_abweichender_Lieferanschrift()
    {
        var (name, kuerzel) = (Name("Muster"), Kuerzel());
        async Task<KundeDto> SatzAsync(string gesucht) => (await ListeAsync<KundeDto>("kunden")).Single(x => x.Name == gesucht);
        var cut = Oeffnen<KundeDialog>();
        Assert.Empty(cut.FindAll("[name^=abweichend], [data-bereich=name-oben]"));
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=kuerzel]").ChangeAsync(kuerzel);
        await cut.Find("[name=rechnungsverfahren]").ChangeAsync("Email");
        await SpeichernAsync(cut, false);
        Assert.Contains("E-Mail-Adresse", cut.Find("[role=alert]").TextContent);
        await cut.Find("[name=rechnungemail]").ChangeAsync("a@example.com");
        await cut.Find("[name=lieferanschrift]").ChangeAsync("Tor 1");
        await SpeichernAsync(cut);
        var oben = await SatzAsync(name);
        Assert.Equal(Rechnungsverfahren.Email, oben.Eigene.Rechnungsverfahren);

        var standort = Name("Werk");
        cut = Oeffnen<KundeDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(standort);
        await cut.Find("[name=parent]").ChangeAsync(oben.Id.ToString());
        // Der Name des Hauptkunden steht fest vor dem Feld.
        Assert.Equal(name, cut.Find("[data-bereich=name-oben]").TextContent);
        Assert.Equal(("Tor 1", true), (cut.Find("[name=lieferanschrift]").GetAttribute("value"), cut.Find("[name=lieferanschrift]").HasAttribute("disabled")));
        await cut.Find("[name=abweichend-lieferanschrift]").ChangeAsync(true);
        Assert.False(cut.Find("[name=lieferanschrift]").HasAttribute("disabled"));
        await cut.Find("[name=lieferanschrift]").ChangeAsync("");
        await SpeichernAsync(cut, false);
        Assert.Contains("angekreuzte Angabe", cut.Find("[role=alert]").TextContent);
        await cut.Find("[name=lieferanschrift]").ChangeAsync("Tor 3");
        await SpeichernAsync(cut);
        var satz = await SatzAsync(standort);
        Assert.Equal((oben.Id, new KundeAngaben(Lieferanschrift: "Tor 3"), $"{name} {standort}"), (satz.ParentId!.Value, satz.Eigene, satz.Anzeigename));

        // Die Liste und die Auswahl im Auftrag zeigen den ganzen Namen.
        var liste = Render<Kunden>();
        liste.WaitForAssertion(() => Assert.Contains($"{name} {standort}", liste.Find("tbody").TextContent));
        var auftrag = Render<AuftragAnsicht>(p => p.Add(a => a.Kunden, [oben, satz]));
        Assert.Equal($"{name} {standort}", auftrag.Find($"[name=kunde] option[value='{satz.Id}']").TextContent.Trim());

        cut = Oeffnen<KundeDialog>(satz);
        Assert.Equal((name, standort), (cut.Find("[data-bereich=name-oben]").TextContent, cut.Find("[name=bezeichnung]").GetAttribute("value")));
        Assert.Empty(cut.FindAll($"[name=parent] option[value='{satz.Id}']"));
        Assert.True(cut.Find("[name=abweichend-lieferanschrift]").HasAttribute("checked"));
        Assert.False(cut.Find("[name=abweichend-kuerzel]").HasAttribute("checked"));
        await cut.Find("[name=abweichend-lieferanschrift]").ChangeAsync(false);
        await SpeichernAsync(cut);
        Assert.Equal((new KundeAngaben(), "Tor 1"), ((await SatzAsync(standort)).Eigene, (await SatzAsync(standort)).Wirksam.Lieferanschrift));
    }

    [Fact]
    public async Task Auftrag_vom_Anlegen_bis_zum_Abschluss()
    {
        var (kundeName, leistungName, bestellung) = (Name("Kunde"), Name("L"), Name("B"));
        var kunde = await _client.AnlegenAsync("api/kunden", new KundeEingabe(kundeName, new(Kuerzel(), Rechnungsverfahren: Rechnungsverfahren.Papier)));
        var leistung = await _client.AnlegenAsync("api/leistungen", new LeistungEingabe(leistungName, 1, 195));
        var fremd = Name("Fremd");
        await _client.AnlegenAsync("api/auftraege", new AuftragEingabe(kunde, AuftragStatus.InArbeit, fremd));
        var cut = Render<Auftraege>();
        bool InListe(string text) => cut.FindAll(".app-teile tbody tr").Any(z => z.TextContent.Contains(text));
        string Gedrueckt() => cut.Find(".es-segmented [aria-pressed=true]").GetAttribute("name")!;
        void Meldung(string text) => cut.WaitForAssertion(() => Assert.Contains(text, cut.Find(".app-einblendung").TextContent));

        // Morgens stehen zuerst die Aufträge in Bearbeitung da, der älteste oben.
        cut.WaitForAssertion(() => Assert.True(InListe(fremd)));
        Assert.Equal("gruppe-InBearbeitung", Gedrueckt());
        Assert.Contains(cut.FindAll(".app-teile th[aria-sort=ascending]"), k => k.TextContent.StartsWith("Seit"));
        Assert.DoesNotContain("Auch inaktive", cut.Markup);

        await cut.Find("[data-aktion=neu]").ClickAsync();
        Assert.Empty(cut.FindAll("[data-bereich=positionen]"));
        await cut.Find("[name=kunde]").ChangeAsync(kunde.ToString());
        await cut.Find("[name=kundenauftrag]").ChangeAsync(bestellung);
        // Vorbelegt mit heute, nur ein Angebot hat noch keinen Auftragseingang.
        var heute = Zeit.Tag(DateTime.UtcNow);
        string? Eingang() => cut.Find("[name=auftragseingang]").GetAttribute("value");
        Assert.Equal(heute.ToString("yyyy-MM-dd"), Eingang());
        await cut.Find("[name=status]").ChangeAsync("Angeboten");
        Assert.True(string.IsNullOrEmpty(Eingang()));
        await cut.Find("[name=status]").ChangeAsync("Beauftragt");
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForElement("[data-bereich=positionen]");
        Meldung("angelegt");
        Assert.Equal(heute, (await ListeAsync<AuftragDto>("auftraege")).Single(a => a.KundenAuftragNr == bestellung).Auftragseingang);
        Assert.Equal("gruppe-Offen", Gedrueckt());
        Assert.True(InListe(bestellung));
        Assert.False(InListe(fremd));
        Assert.True(cut.Find("[data-aktion=bauteile]").HasAttribute("disabled"));

        // Der Preis kommt aus der Leistung und lässt sich ändern.
        await cut.Find("[name=leistung]").ChangeAsync(leistung.ToString());
        Assert.Equal("195", cut.Find("[name=preis]").GetAttribute("value")!.Split('.')[0]);
        await cut.Find("[name=menge]").ChangeAsync("4");
        await cut.Find("[name=preis]").ChangeAsync("300.5");
        await cut.Find("[data-bereich=positionen] form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Equal("1.202,00\u00A0€", cut.Find("[data-bereich=summe]").TextContent));
        cut.WaitForAssertion(() => Assert.Contains("0 von 1", cut.Find(".app-teile tbody").TextContent));
        await cut.Find("[data-bereich=positionen] tbody input[type=checkbox]").ChangeAsync(true);
        cut.WaitForAssertion(() => Assert.Contains("1 von 1", cut.Find(".app-teile tbody").TextContent));

        await cut.Find("[data-aktion=bauteile]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Contains("keine Teile benötigt", cut.Find("dialog").TextContent));
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
        Assert.Empty(cut.FindAll("dialog"));

        await cut.Find("[data-aktion=pdf-neu]").ClickAsync();
        cut.WaitForElement("dialog input[type=file]");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([.. "%PDF-1.7"u8], "Bestellung.pdf"));
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Bestellung", cut.Find("[data-bereich=dokumente]").TextContent));

        // Der nächste Schritt führt durch alle Status. Der Auftrag wechselt dabei die Gruppe.
        async Task WeiterAsync(string status, string gruppe)
        {
            await cut.Find("[data-aktion=naechster-status]").ClickAsync();
            Meldung($"ist jetzt {status}");
            await cut.Find($"[name=gruppe-{gruppe}]").ClickAsync();
            cut.WaitForAssertion(() => Assert.True(InListe(bestellung)));
            cut.WaitForElement("[data-bereich=positionen]");
        }
        await WeiterAsync("in Arbeit", "InBearbeitung");
        await WeiterAsync("versendet", "InBearbeitung");
        await WeiterAsync("abgerechnet", "Abgeschlossen");
        Assert.Empty(cut.FindAll("[data-aktion=naechster-status], [data-bereich=positionen] form"));
        Assert.True(cut.Find("[data-bereich=positionen] tbody input[type=checkbox]").HasAttribute("disabled"));

        // Zurücksetzen geht über die Auswahl, danach sind die Positionen wieder frei.
        await cut.Find("[name=status]").ChangeAsync("InArbeit");
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        Meldung("ist jetzt in Arbeit");
        await cut.Find("[name=gruppe-alle]").ClickAsync();
        await cut.WaitForElement("[data-bereich=positionen] tbody tr").ClickAsync();
        await cut.Find("[data-aktion=position-entfernen]").ClickAsync();
        await cut.WaitForElement("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Noch keine Positionen", cut.Find("[data-bereich=positionen]").TextContent));
    }
}
