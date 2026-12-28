using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ngBVA.Service;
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
        cut.WaitForAssertion(() => Assert.True(cut.Find($"[name=merkmal-{geerbt}]").HasAttribute("disabled")));
        await cut.Find($"[name=merkmal-{eigen}]").ChangeAsync(true);
        await SpeichernAsync(cut);

        var satz = (await ListeAsync<FamilieDto>("familien")).Single(x => x.Bezeichnung == name);
        Assert.Equal(oben, satz.ParentId);
        Assert.Equal([eigen], (await _client.HolenAsync<List<MerkmalDto>>($"api/familien/{satz.Id}/merkmale?nurEigene=true")).Select(m => m.Id));

        var aendern = Oeffnen<FamilieDialog>(satz);
        await aendern.Find($"[name=merkmal-{eigen}]").ChangeAsync(false);
        await SpeichernAsync(aendern);
        Assert.Equal([geerbt], (await _client.HolenAsync<List<MerkmalDto>>($"api/familien/{satz.Id}/merkmale")).Select(m => m.Id));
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
    public async Task Stueckliste_mit_Position_anlegen_und_Position_entfernen()
    {
        var teilName = Name("Teil");
        await _client.AnlegenAsync("api/teile", new TeilEingabe(teilName, await FamilieAsync()));
        var name = Name("SL");
        var cut = Oeffnen<StuecklisteDialog>();
        await cut.Find("[name=bezeichnung]").ChangeAsync(name);
        await cut.Find("[name=teil-suche]").InputAsync(teilName);
        await cut.WaitForElement("[data-aktion=teil-waehlen]").ClickAsync();
        await cut.Find("[name=menge]").ChangeAsync("2");
        await cut.Find("[name=position]").ChangeAsync("C1");
        await cut.Find("[data-aktion=position-hinzu]").ClickAsync();
        await SpeichernAsync(cut);

        var satz = (await ListeAsync<StuecklisteDto>("stuecklisten")).Single(x => x.Bezeichnung == name);
        var pos = Assert.Single(await _client.HolenAsync<List<PositionDto>>($"api/stuecklisten/{satz.Id}/positionen"));
        Assert.Equal((teilName, 2m, "C1"), (pos.Teil, pos.Menge, pos.Position));

        var aendern = Oeffnen<StuecklisteDialog>(satz);
        await aendern.Find("[data-aktion=position-weg]").ClickAsync();
        await SpeichernAsync(aendern);
        Assert.Empty(await _client.HolenAsync<List<PositionDto>>($"api/stuecklisten/{satz.Id}/positionen"));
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
    [InlineData(typeof(Stuecklisten))]
    [InlineData(typeof(Familien))]
    [InlineData(typeof(Merkmale))]
    [InlineData(typeof(Kataloge))]
    [InlineData(typeof(Einheiten))]
    [InlineData(typeof(Lieferanten))]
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
        await cut.Find("dialog form").SubmitAsync();
        Erwartet("C7");
        var pos = Assert.Single(await Positionen());
        Assert.Equal((teil, 3m, "C7"), (pos.TeilId, pos.Menge, pos.Position));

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
        Assert.Equal(7, links.Count(l => l.StartsWith("/stammdaten/")));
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

    [Theory]
    [InlineData(typeof(Auftraege))]
    public void Fehlende_Seite_zeigt_Platzhalter(Type seite)
    {
        var cut = Render(b => { b.OpenComponent(0, seite); b.CloseComponent(); });
        Assert.Contains("In Vorbereitung", cut.Markup);
        Assert.Empty(cut.FindAll("button"));
    }
}
