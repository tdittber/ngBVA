using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ngBVA.Web.Components;
using ngBVA.Web.Components.Dialoge;
using ngBVA.Web.Components.Seiten;

namespace ngBVA.Web.Tests;

public class LebenslaufTests : BunitContext, IClassFixture<ServiceFixture>
{
    private static int _zaehler;
    private readonly ServiceClient _client;
    private List<int>? _angelegt;
    private int _geschlossen;

    private record Testauftrag(int Id, int Nummer, int Kunde, List<AuftragPosDto> Positionen);

    public LebenslaufTests(ServiceFixture fixture)
    {
        _client = fixture.Client;
        Services.AddSingleton(_client);
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection().Build());
        Services.AddScoped<Sitzung>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        DefaultWaitTimeout = TimeSpan.FromSeconds(5);
    }

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";
    private static string VonHand() => $"20240316{Interlocked.Increment(ref _zaehler):000}";

    private async Task<Testauftrag> AuftragAsync(int? kunde = null, int kategorie = 1, params decimal[] mengen)
    {
        kunde ??= await _client.AnlegenAsync("api/kunden", new KundeEingabe(Name("Kunde"), new(Guid.NewGuid().ToString("N")[..10], Rechnungsverfahren: Rechnungsverfahren.Papier)));
        var id = await _client.AnlegenAsync("api/auftraege", new AuftragEingabe(kunde.Value, KundenAuftragNr: Name("B")));
        foreach (var menge in mengen)
            await _client.AnlegenAsync($"api/auftraege/{id}/positionen", new AuftragPosEingabe(
                await _client.AnlegenAsync("api/leistungen", new LeistungEingabe(Name("L"), kategorie, 195, Kuerzel: kategorie == 1 ? "8AT16" : null)), menge));
        return new(id, (await AuftragSatzAsync(id)).Nummer, kunde.Value, (await DetailAsync(id)).Positionen);
    }

    private Task<AuftragDetail> DetailAsync(int id) => _client.HolenAsync<AuftragDetail>($"api/auftraege/{id}");
    private async Task<AuftragDto> AuftragSatzAsync(int id) => (await _client.HolenAsync<List<AuftragDto>>("api/auftraege")).Single(a => a.Id == id);
    private async Task<LebenslaufDto> SatzAsync(int id) => (await _client.HolenAsync<List<LebenslaufDto>>("api/lebenslaeufe")).Single(k => k.Id == id);
    private async Task<List<int>> EingangAsync(Testauftrag a, int pos, int anzahl) =>
        (await _client.EingangAsync(a.Id, new([.. Enumerable.Repeat(new EingangNeu(a.Positionen[pos].Id), anzahl)], [], "test"))).NeueIds;
    private Task VersendenAsync(Testauftrag a) => _client.AendernAsync($"api/auftraege/{a.Id}", new AuftragEingabe(a.Kunde, AuftragStatus.Versendet, Benutzer: "test"));

    private async Task<IRenderedComponent<EingangDialog>> DialogAsync(Testauftrag a)
    {
        (_angelegt, _geschlossen) = (null, 0);
        var (satz, positionen) = (await AuftragSatzAsync(a.Id), (await DetailAsync(a.Id)).Positionen);
        var kunden = await _client.HolenAsync<List<KundeDto>>("api/kunden?auchInaktive=true");
        var cut = Render<EingangDialog>(p => p.Add(d => d.Auftrag, satz).Add(d => d.Kunden, kunden).Add(d => d.Positionen, positionen)
            .Add(d => d.Angelegt, (List<int> ids) => _angelegt = ids).Add(d => d.Geschlossen, () => _geschlossen++));
        cut.WaitForElement("[name=code]");
        return cut;
    }

    private static List<IElement> Nummern(IRenderedComponent<EingangDialog> cut) => [.. cut.FindAll("[name^=nummer-]")];
    private static string[] Werte(IRenderedComponent<EingangDialog> cut) => [.. Nummern(cut).Select(n => n.GetAttribute("value")!)];

    [Fact]
    public async Task Eingang_schlaegt_fehlende_Mengen_und_Nummern_vor()
    {
        var a = await AuftragAsync(mengen: [4, 1.5m, 1]);
        await EingangAsync(a, 0, 1);
        await EingangAsync(a, 2, 2);
        var cut = await DialogAsync(a);
        Assert.Equal(["3", "1", "0"], cut.FindAll("[name^=anzahl-]").Select(x => x.GetAttribute("value")));
        var nummern = Werte(cut);
        Assert.Equal(4, nummern.Length);
        Assert.Equal(Enumerable.Range(0, 4).Select(i => (long.Parse(nummern[0]) + i).ToString()), nummern);
        Assert.DoesNotContain("mehr als bestellt", cut.Markup);

        await cut.Find($"[name=anzahl-{a.Positionen[0].Id}]").ChangeAsync("5");
        cut.WaitForAssertion(() => Assert.Equal(6, Werte(cut).Distinct().Count()));
        Assert.Contains("mehr als bestellt", cut.Markup);
        await cut.Find("[name=benutzer]").ChangeAsync("test");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(1, _geschlossen));
        Assert.Equal(6, _angelegt!.Count);
        Assert.Equal("test", Services.GetRequiredService<Sitzung>().Benutzer);
    }

    [Fact]
    public async Task Geaenderte_Nummer_wird_uebernommen_die_uebrigen_vergibt_der_Service()
    {
        var (a, nummer) = (await AuftragAsync(mengen: [3]), VonHand());
        var cut = await DialogAsync(a);
        await Nummern(cut)[1].ChangeAsync(nummer);
        // Das geänderte Feld bleibt an seiner Stelle.
        cut.WaitForAssertion(() => Assert.Equal(nummer, Werte(cut)[1]));
        // Eine andere Anzahl lässt die Nummer von Hand stehen.
        await cut.Find("[name^=anzahl-]").ChangeAsync("4");
        cut.WaitForAssertion(() => Assert.Equal(4, Nummern(cut).Count));
        Assert.Contains(nummer, Werte(cut));
        // Inzwischen vergibt jemand anders die vorgeschlagenen Nummern.
        await EingangAsync(await AuftragAsync(mengen: [1]), 0, 5);

        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Contains("Benutzer", cut.Find("[role=alert]").TextContent));
        await cut.Find("[name=benutzer]").ChangeAsync("test");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(1, _geschlossen));
        var vergeben = new List<string>();
        foreach (var id in _angelegt!)
            vergeben.Add((await SatzAsync(id)).Nummer);
        Assert.Equal(4, vergeben.Distinct().Count());
        Assert.Contains(nummer, vergeben);
    }

    [Fact]
    public async Task Scan_mit_Enter_fuegt_hinzu_ohne_zu_speichern()
    {
        var alt = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(alt, 0, 1))[0];
        await VersendenAsync(alt);
        var satz = await SatzAsync(id);
        var neu = await AuftragAsync(alt.Kunde, mengen: [2, 2]);
        var cut = await DialogAsync(neu);
        async Task ScannenAsync(string code)
        {
            await cut.Find("[name=code]").InputAsync(code);
            await cut.Find("form").SubmitAsync();
        }
        await ScannenAsync(satz.Kennung.ToLowerInvariant());
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll($"[name=garantie-{id}]")));
        Assert.True(string.IsNullOrEmpty(cut.Find("[name=code]").GetAttribute("value")));
        Assert.Contains(satz.Kennung, cut.Markup);
        Assert.Contains($"letzter Versand {Zeit.Tag(satz.LetzterVersand!.Value):dd.MM.yyyy}", cut.Markup);
        // Die gescannte zählt schon zur ersten Position.
        Assert.Equal(["1", "2"], cut.FindAll("[name^=anzahl-]").Select(x => x.GetAttribute("value")));
        await ScannenAsync(satz.Nummer);
        cut.WaitForAssertion(() => Assert.True(string.IsNullOrEmpty(cut.Find("[name=code]").GetAttribute("value"))));
        Assert.Single(cut.FindAll($"[name=garantie-{id}]"));
        await ScannenAsync("XX-1");
        cut.WaitForAssertion(() => Assert.Contains("keinen Lebenslauf", cut.Find("[role=alert]").TextContent));
        Assert.Equal(0, _geschlossen);

        await cut.Find("[name=code]").InputAsync("");
        foreach (var anzahl in cut.FindAll("[name^=anzahl-]").Select(x => x.GetAttribute("name")).ToList())
            await cut.Find($"[name={anzahl}]").ChangeAsync("0");
        await cut.Find($"[name=position-{id}]").ChangeAsync(neu.Positionen[1].Id.ToString());
        await cut.Find($"[name=garantie-{id}]").ChangeAsync("Ja");
        await cut.Find("[name=benutzer]").ChangeAsync("test");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(1, _geschlossen));
        Assert.Empty(_angelegt!);
        var garantie = (await DetailAsync(neu.Id)).Positionen[2];
        Assert.Equal((neu.Positionen[1].LeistungId, 0m, 1), (garantie.LeistungId, garantie.Preis, garantie.Eingegangen));

        // Was noch bei uns ist, kommt gar nicht erst in die Liste.
        var dritter = await DialogAsync(await AuftragAsync(alt.Kunde, mengen: [1]));
        await dritter.Find("[name=code]").InputAsync(satz.Nummer);
        await dritter.Find("form").SubmitAsync();
        dritter.WaitForAssertion(() => Assert.Contains("noch bei uns", dritter.Find("[role=alert]").TextContent));
        Assert.Empty(dritter.FindAll("[name^=garantie-]"));
    }

    [Fact]
    public async Task Scan_warnt_sofort_bei_einem_anderen_Hauptkunden()
    {
        var alt = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(alt, 0, 1))[0];
        await VersendenAsync(alt);
        var satz = await SatzAsync(id);
        async Task<IRenderedComponent<EingangDialog>> ScannenAsync(Testauftrag a)
        {
            var dialog = await DialogAsync(a);
            await dialog.Find("[name=code]").InputAsync(satz.Kennung);
            await dialog.Find("form").SubmitAsync();
            dialog.WaitForElement($"[name=garantie-{id}]");
            return dialog;
        }
        // Ein Standort desselben Kunden ist kein Grund für einen Hinweis.
        var standort = await _client.AnlegenAsync("api/kunden", new KundeEingabe("Dresden", new(), alt.Kunde));
        Assert.Empty((await ScannenAsync(await AuftragAsync(standort, mengen: [1]))).FindAll("[data-bereich=anderer-kunde]"));

        var fremd = await AuftragAsync(mengen: [1]);
        var cut = await ScannenAsync(fremd);
        Assert.Contains(satz.Kunde, cut.Find("[data-bereich=anderer-kunde]").TextContent);
        // Gewarnt wird nur, erfassen geht trotzdem.
        await cut.Find("[name=benutzer]").ChangeAsync("test");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal(1, _geschlossen));
        Assert.Equal(fremd.Id, (await SatzAsync(id)).AuftragId);
    }

    [Fact]
    public async Task Enter_ohne_Code_speichert_den_Eingang_nicht()
    {
        var a = await AuftragAsync(mengen: [2]);
        var cut = await DialogAsync(a);
        Assert.Equal("Anlegen und Codes drucken", cut.Find("[data-aktion=dialog-speichern]").TextContent);
        // Der Scanner trifft das Feld Benutzer und schickt danach Enter.
        await cut.Find("[name=benutzer]").ChangeAsync("testBE-8AT16-20240101001");
        await cut.Find("form").SubmitAsync();
        Assert.Equal(0, _geschlossen);
        Assert.Equal(0, (await DetailAsync(a.Id)).BeiUns);
        // Ohne Enter hilft der Browser nur mit einem Knopf zum Absenden, das ist Hinzufügen.
        Assert.Equal("code-hinzu", Assert.Single(cut.FindAll("button[type=submit]")).GetAttribute("data-aktion"));

        // Ein Code, der noch im Feld steht, geht beim Speichern nicht unter.
        await cut.Find("[name=code]").InputAsync("XX-1");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Contains("noch ein Code", cut.Find("[role=alert]").TextContent));
        Assert.Equal(0, (await DetailAsync(a.Id)).BeiUns);
    }

    [Fact]
    public async Task Kopf_speichern_laesst_einen_inzwischen_geaenderten_Status_stehen()
    {
        var a = await AuftragAsync(mengen: [1]);
        var cut = await SeiteAsync(a);
        await EingangAsync(a, 0, 1);
        await cut.Find("[name=bemerkung]").ChangeAsync("eilig");
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Gespeichert", cut.Markup));
        Assert.Equal((AuftragStatus.InArbeit, "eilig"), ((await AuftragSatzAsync(a.Id)).Status, (await AuftragSatzAsync(a.Id)).Bemerkung));
        // Die Auswahl zeigt danach den gespeicherten Status.
        cut.WaitForAssertion(() => Assert.Equal("InArbeit", cut.Find("[name=status]").GetAttribute("value")));
    }

    private async Task<IRenderedComponent<Auftraege>> SeiteAsync(Testauftrag a)
    {
        var cut = Render<Auftraege>();
        await cut.WaitForElement("[name=gruppe-alle]").ClickAsync();
        await WaehlenAsync(cut, (await AuftragSatzAsync(a.Id)).KundenAuftragNr!);
        Geladen(cut);
        return cut;
    }

    /// <summary>Während des Ladens sind die Knöpfe gesperrt und ein Absenden bleibt ohne Wirkung.</summary>
    private static void Geladen(IRenderedComponent<Auftraege> cut) => cut.WaitForAssertion(() =>
    {
        cut.Find("[data-bereich=positionen]");
        Assert.False(cut.Find("[data-aktion=naechster-status]").HasAttribute("disabled"));
    });

    private static async Task WaehlenAsync<T>(IRenderedComponent<T> cut, string text) where T : IComponent
    {
        cut.WaitForAssertion(() => Assert.Contains(text, cut.Find(".app-teile tbody").TextContent));
        await cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(text)).ClickAsync();
    }

    [Theory]
    [InlineData("gruppe-alle")]
    [InlineData("gruppe-Offen")]
    public async Task Auftrag_zeigt_Eingegangen_und_bietet_die_Codes_an(string gruppe)
    {
        var a = await AuftragAsync(mengen: [2]);
        var cut = await SeiteAsync(a);
        await cut.Find($"[name={gruppe}]").ClickAsync();
        Assert.Empty(cut.FindAll("[data-aktion=codes]"));
        await cut.WaitForElement("[data-aktion=eingang]").ClickAsync();
        await cut.WaitForElement("dialog [name=benutzer]").ChangeAsync("test");
        await cut.Find("[data-aktion=dialog-speichern]").ClickAsync();
        cut.WaitForAssertion(() => Assert.StartsWith("druck/codes?ids=", cut.Find("[data-aktion=neue-codes]").GetAttribute("href")));
        Assert.Contains(JSInterop.Invocations, i => i.Identifier == "open");
        // Der Auftrag ist jetzt in Arbeit und bleibt trotzdem gewählt.
        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find("[data-bereich=positionen] tbody tr").Children[2].TextContent.Trim()));
        Assert.Equal($"druck/codes?auftragId={a.Id}", cut.Find("[data-aktion=codes]").GetAttribute("href"));
        // Erneutes Speichern darf den neuen Status nicht überschreiben.
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Gespeichert", cut.Markup));
        Assert.Equal(AuftragStatus.InArbeit, (await AuftragSatzAsync(a.Id)).Status);
    }

    private async Task<string> KundenAuftragAsync(Testauftrag a) => (await AuftragSatzAsync(a.Id)).KundenAuftragNr!;

    [Fact]
    public async Task Ungespeicherte_Aenderungen_gehen_nicht_ohne_Rueckfrage_verloren()
    {
        var (a, b) = (await AuftragAsync(mengen: [1]), await AuftragAsync(mengen: [1]));
        var (textA, textB) = (await KundenAuftragAsync(a), await KundenAuftragAsync(b));
        var cut = await SeiteAsync(a);
        string Titel() => cut.Find(".app-auftrag h2").TextContent;
        async Task AbbrechenAsync()
        {
            Assert.Contains("nicht gespeichert", cut.WaitForElement("dialog").TextContent);
            await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
            Assert.Empty(cut.FindAll("dialog"));
            Assert.StartsWith(a.Nummer.ToString(), Titel());
            Assert.Equal("eilig", cut.Find("[name=bemerkung]").GetAttribute("value"));
        }
        // Ohne Änderung keine Rückfrage.
        await WaehlenAsync(cut, textB);
        Assert.StartsWith(b.Nummer.ToString(), Titel());
        await WaehlenAsync(cut, textA);
        Assert.Empty(cut.FindAll("dialog"));
        Geladen(cut);

        await cut.Find("[name=bemerkung]").ChangeAsync("eilig");
        // Dieselbe Zeile verwirft nichts.
        await WaehlenAsync(cut, textA);
        Assert.Empty(cut.FindAll("dialog"));
        await WaehlenAsync(cut, textB);
        await AbbrechenAsync();
        await cut.Find("[data-aktion=neu]").ClickAsync();
        await AbbrechenAsync();
        // Suche und Filter blenden nur die Zeile aus, die Ansicht bleibt mit den Eingaben stehen.
        await cut.Find("input[type=search]").InputAsync(textB);
        await cut.Find("[name=gruppe-Abgeschlossen]").ClickAsync();
        Assert.Equal("eilig", cut.Find("[name=bemerkung]").GetAttribute("value"));
        await cut.Find("[name=gruppe-alle]").ClickAsync();
        await cut.Find("input[type=search]").InputAsync("");

        await WaehlenAsync(cut, textB);
        await cut.WaitForElement("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.StartsWith(b.Nummer.ToString(), Titel()));
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Null((await AuftragSatzAsync(a.Id)).Bemerkung);
        Geladen(cut);
        // Gespeichert ist gespeichert: keine Rückfrage, und ohne Änderung gilt der Filter wieder.
        await cut.Find("[name=bemerkung]").ChangeAsync("fertig");
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        // Der Knopf ist auch während des Speicherns gesperrt, fertig ist es erst, wenn nichts mehr offen ist.
        cut.WaitForAssertion(() => Assert.False(cut.FindComponent<UngespeichertSchutz>().Instance.Offen));
        await WaehlenAsync(cut, textA);
        Assert.Empty(cut.FindAll("dialog"));
        await cut.Find("input[type=search]").InputAsync(textB);
        Assert.Empty(cut.FindAll(".app-auftrag"));
    }

    [Fact]
    public async Task Seitenwechsel_fragt_bei_ungespeicherten_Aenderungen()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = await SeiteAsync(await AuftragAsync(mengen: [1]));
        navigation.NavigateTo("lebenslaeufe");
        Assert.EndsWith("/lebenslaeufe", navigation.Uri);
        await cut.Find("[name=bemerkung]").ChangeAsync("eilig");
        navigation.NavigateTo("leistungen");
        cut.WaitForElement("dialog");
        Assert.EndsWith("/lebenslaeufe", navigation.Uri);
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
        navigation.NavigateTo("leistungen?x=1");
        await cut.WaitForElement("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.EndsWith("/leistungen?x=1", navigation.Uri));
    }

    [Fact]
    public async Task Neuer_Satz_fragt_nur_wenn_etwas_eingegeben_ist()
    {
        var a = await AuftragAsync(mengen: [1]);
        var text = await KundenAuftragAsync(a);
        var cut = await SeiteAsync(a);
        await cut.Find("[data-aktion=neu]").ClickAsync();
        await WaehlenAsync(cut, text);
        Assert.Empty(cut.FindAll("dialog"));
        await cut.Find("[data-aktion=neu]").ClickAsync();
        await cut.Find("[name=kunde]").ChangeAsync(a.Kunde.ToString());
        await WaehlenAsync(cut, text);
        await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
        // Das Anlegen wählt den neuen Auftrag ohne Rückfrage.
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForElement("[data-bereich=positionen]");
        Assert.Empty(cut.FindAll("dialog"));
        await WaehlenAsync(cut, text);
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public async Task Auftrag_buendelt_seine_Funktionen_im_Menue()
    {
        var a = await AuftragAsync(mengen: [1]);
        await EingangAsync(a, 0, 1);
        var cut = await SeiteAsync(a);
        cut.WaitForElement("[data-aktion=codes]");
        Assert.Equal(["eingang", "codes", "bauteile", "naechster-status"], cut.FindAll(".app-menue [data-aktion]").Select(x => x.GetAttribute("data-aktion")));
        // Daneben steht nur noch Speichern.
        Assert.Equal(["menue", "speichern"], cut.FindAll(".app-auftrag > .app-detail-kopf .app-kartenaktionen > [data-aktion]").Select(x => x.GetAttribute("data-aktion")));
        Assert.Equal(cut.Find(".app-menue").Id, cut.Find("[data-aktion=menue]").GetAttribute("popovertarget"));
        // Ein neuer Auftrag hat noch keine Funktionen.
        await cut.Find("[data-aktion=neu]").ClickAsync();
        Assert.Empty(cut.FindAll("[data-aktion=menue]"));
    }

    [Theory]
    [InlineData(null, "n.D.", "nicht definiert", "app-nd")]
    [InlineData(Pruefstatus.Io, "IO", "in Ordnung", "app-io")]
    [InlineData(Pruefstatus.Nio, "NIO", "nicht in Ordnung", "app-nio")]
    public void Gesamtstatus_hat_Kreis_Text_und_Erklaerung(Pruefstatus? status, string text, string erklaerung, string farbe)
    {
        var symbol = Render<Gesamtstatus>(p => p.Add(x => x.Status, status)).Find(".app-gesamtstatus");
        Assert.Equal(text, symbol.TextContent.Trim());
        Assert.Equal($"Gesamtstatus: {erklaerung}", symbol.GetAttribute("title"));
        Assert.Contains(farbe, symbol.ClassList);
    }

    [Fact]
    public async Task Lebenslauf_zeigt_den_Gesamtstatus_in_Liste_und_Kopf()
    {
        var a = await AuftragAsync(mengen: [1]);
        var satz = await SatzAsync((await EingangAsync(a, 0, 1))[0]);
        var cut = await LebenslaeufeAsync(satz.Kennung);
        Assert.Equal("n.D.", cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(satz.Kennung)).QuerySelector(".app-gesamtstatus")!.TextContent.Trim());
        Assert.NotNull(cut.Find(".app-lebenslauf > .app-detail-kopf .app-gesamtstatus.app-nd"));
    }

    [Fact]
    public async Task Ohne_Reparatur_gibt_es_keinen_Eingang()
    {
        var cut = await SeiteAsync(await AuftragAsync(kategorie: 2, mengen: [2]));
        cut.WaitForElement("[data-bereich=positionen] tbody tr");
        Assert.Empty(cut.FindAll("[data-aktion=eingang]"));
    }

    [Fact]
    public async Task Versenden_fragt_bei_Komponenten_nach()
    {
        var a = await AuftragAsync(mengen: [2]);
        await EingangAsync(a, 0, 2);
        var cut = await SeiteAsync(a);
        cut.WaitForElement("[data-aktion=codes]");
        await cut.Find("[data-aktion=naechster-status]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Contains("2 Komponenten", cut.Find("dialog").TextContent));
        await cut.Find("dialog [data-aktion=abbrechen]").ClickAsync();
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Equal("InArbeit", cut.Find("[name=status]").GetAttribute("value"));
        Assert.Equal(AuftragStatus.InArbeit, (await AuftragSatzAsync(a.Id)).Status);

        // Dasselbe gilt für die Auswahl des Status.
        await cut.Find("[name=status]").ChangeAsync("Abgerechnet");
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        await cut.WaitForElement("dialog [name=benutzer]").ChangeAsync("test");
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("ist jetzt abgerechnet", cut.Markup));
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Equal((AuftragStatus.Abgerechnet, 0), ((await AuftragSatzAsync(a.Id)).Status, (await DetailAsync(a.Id)).BeiUns));
    }

    private async Task<IRenderedComponent<Lebenslaeufe>> LebenslaeufeAsync(string? kennung = null, bool alle = false)
    {
        var cut = Render<Lebenslaeufe>();
        cut.WaitForElement(".app-teile tbody tr");
        if (alle)
            await cut.Find("[name=alle]").ClickAsync();
        if (kennung is not null)
        {
            await WaehlenAsync(cut, kennung);
            cut.WaitForElement("[data-bereich=vorgang]");
        }
        return cut;
    }

    private async Task<List<VorgangDto>> VorgaengeAsync(int id) => (await _client.HolenAsync<LebenslaufDetail>($"api/lebenslaeufe/{id}")).Vorgaenge;

    [Fact]
    public async Task Lebenslaeufe_zeigen_zuerst_was_bei_uns_ist()
    {
        var (versendet, hier) = (await AuftragAsync(mengen: [1]), await AuftragAsync(mengen: [1]));
        var weg = await SatzAsync((await EingangAsync(versendet, 0, 1))[0]);
        await VersendenAsync(versendet);
        var da = await SatzAsync((await EingangAsync(hier, 0, 1))[0]);
        var cut = await LebenslaeufeAsync();
        string Liste() => cut.Find(".app-teile tbody").TextContent;
        Assert.Contains(da.Kennung, Liste());
        Assert.DoesNotContain(weg.Kennung, Liste());
        Assert.Contains("Bei uns (", cut.Find("[name=bei-uns]").TextContent);
        Assert.Empty(cut.FindAll("[data-aktion=neu]"));
        // Der neueste Vorgang steht oben.
        Assert.Contains(da.Kennung, cut.Find(".app-teile tbody tr").TextContent);

        await cut.Find("[name=alle]").ClickAsync();
        Assert.Contains(weg.Kennung, Liste());
        foreach (var suche in new[] { weg.Kennung, weg.Nummer, weg.Leistung })
        {
            await cut.Find("input[type=search]").InputAsync(suche);
            Assert.Contains(weg.Kennung, Assert.Single(cut.FindAll(".app-teile tbody tr")).TextContent);
        }
    }

    [Fact]
    public async Task Lebenslauf_zeigt_Vorgaenge_und_laesst_sich_pflegen()
    {
        var alt = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(alt, 0, 1))[0];
        await VersendenAsync(alt);
        var neu = await AuftragAsync(alt.Kunde, mengen: [1]);
        await _client.EingangAsync(neu.Id, new([], [new(id, neu.Positionen[0].Id, Garantie.Offen)], "test"));
        var cut = await LebenslaeufeAsync((await SatzAsync(id)).Kennung);

        Assert.Contains("n.D.", cut.Find(".app-lebenslauf .app-detail-kopf").TextContent);
        Assert.Equal(neu.Nummer.ToString(), cut.Find($".app-lebenslauf a[href='auftraege?auftrag={neu.Id}']").TextContent);
        Assert.Equal($"druck/codes?ids={id}", cut.Find("[data-aktion=code]").GetAttribute("href"));
        Assert.Equal(["Eingang", "Versand", "Eingang"], cut.FindAll("[data-bereich=vorgang] strong").Select(x => x.TextContent));

        var eingang = (await VorgaengeAsync(id))[0].Id;
        await cut.Find("[name=seriennummer]").ChangeAsync("SN 7");
        await cut.Find("[name=klaerung]").ChangeAsync(true);
        await cut.Find($"[name=fehler-{eingang}]").ChangeAsync("geht nicht an");
        await cut.Find($"[name=garantie-{eingang}]").ChangeAsync("Ja");
        await cut.Find(".app-lebenslauf form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Gespeichert", cut.Markup));
        Assert.Equal(("SN 7", true), ((await SatzAsync(id)).Seriennummer, (await SatzAsync(id)).KlaerungKz));
        Assert.Equal(("geht nicht an", Garantie.Ja), ((await VorgaengeAsync(id))[0].Fehlerbeschreibung, (await VorgaengeAsync(id))[0].Garantie));
        Assert.Equal(2, (await DetailAsync(neu.Id)).Positionen.Count);

        // Fehler bleiben beim Lebenslauf stehen.
        await cut.Find($"[name=garantie-{eingang}]").ChangeAsync("Nein");
        await cut.Find(".app-lebenslauf form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("zurücknehmen", cut.Find(".app-lebenslauf [role=alert]").TextContent));

        // Ein angehängtes Bild verwirft keine Eingabe.
        await cut.Find($"[name=fehler-{eingang}]").ChangeAsync("noch nicht gespeichert");
        await cut.Find("[data-bereich=vorgang] [data-aktion=bild-neu]").ClickAsync();
        cut.WaitForElement("dialog input[type=file]");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([0xFF, 0xD8, 0xFF, 0xE0], "Platine.jpg"));
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Platine", cut.Find("[data-bereich=vorgang]").TextContent));
        Assert.Equal("noch nicht gespeichert", cut.Find($"[name=fehler-{eingang}]").GetAttribute("value"));
    }

    [Fact]
    public async Task Bereiche_lassen_sich_einklappen_ohne_Eingaben_zu_verlieren()
    {
        var a = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(a, 0, 1))[0];
        await VersendenAsync(a);
        var cut = await LebenslaeufeAsync((await SatzAsync(id)).Kennung, alle: true);
        // Kopf, Versand und Eingang: Zuerst ist alles zu.
        bool[] Offen()
        {
            var offen = cut.FindAll(".app-lebenslauf [data-aktion=klappen]").Select(k => k.GetAttribute("aria-expanded") == "true").ToArray();
            Assert.Equal(offen, cut.FindAll(".app-klappinhalt").Select(b => !b.HasAttribute("hidden")));
            return offen;
        }
        Task KlappenAsync(int i) => cut.FindAll(".app-lebenslauf [data-aktion=klappen]")[i].ClickAsync();
        Assert.Equal([false, false, false], Offen());

        await KlappenAsync(2);
        Assert.Equal([false, false, true], Offen());
        await KlappenAsync(0);
        await KlappenAsync(1);
        Assert.Equal([true, true, true], Offen());
        await cut.Find("[name=seriennummer]").ChangeAsync("SN 9");
        await cut.Find("[name^=fehler-]").ChangeAsync("kein Bild");
        foreach (var i in new[] { 0, 1, 2 })
            await KlappenAsync(i);
        Assert.Equal([false, false, false], Offen());

        // Auch zugeklappt wird alles gespeichert, und die Bereiche bleiben zu.
        await cut.Find(".app-lebenslauf form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Gespeichert", cut.Markup));
        Assert.Equal("SN 9", (await SatzAsync(id)).Seriennummer);
        Assert.Contains(await VorgaengeAsync(id), v => v.Fehlerbeschreibung == "kein Bild");
        Assert.Equal([false, false, false], Offen());
    }

    [Fact]
    public async Task Hinweis_mit_Dokument_eintragen()
    {
        var a = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(a, 0, 1))[0];
        var cut = await LebenslaeufeAsync((await SatzAsync(id)).Kennung);
        await cut.Find("[name=seriennummer]").ChangeAsync("noch offen");
        await cut.Find("[data-aktion=hinweis-neu]").ClickAsync();
        bool Gesperrt() => cut.Find("[data-aktion=dialog-speichern]").HasAttribute("disabled");
        Assert.True(Gesperrt());
        await cut.Find("dialog [name=hinweis]").InputAsync("Gehäuse verkratzt");
        Assert.False(Gesperrt());
        await cut.Find("dialog [name=benutzer]").ChangeAsync("td");
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        Assert.Equal("td", Services.GetRequiredService<Sitzung>().Benutzer);

        // Der neue Eintrag ist offen, der Rest bleibt zu und behält seine Eingaben.
        IElement Vorgang() => cut.FindAll("[data-bereich=vorgang]")[0];
        cut.WaitForAssertion(() => Assert.Equal("Hinweis", Vorgang().QuerySelector("strong")!.TextContent));
        Assert.Contains("Gehäuse verkratzt", Vorgang().TextContent);
        Assert.Equal(["false", "true", "false"], cut.FindAll(".app-lebenslauf [data-aktion=klappen]").Select(k => k.GetAttribute("aria-expanded")));
        Assert.Equal("noch offen", cut.Find("[name=seriennummer]").GetAttribute("value"));

        await cut.Find("[data-bereich=vorgang] [data-aktion=bild-neu]").ClickAsync();
        cut.WaitForElement("dialog input[type=file]");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([0xFF, 0xD8, 0xFF, 0xE0], "Kratzer.jpg"));
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("Kratzer", Vorgang().TextContent));
    }

    [Fact]
    public async Task Fehlerfassung_zuruecknehmen()
    {
        var a = await AuftragAsync(mengen: [1]);
        var id = (await EingangAsync(a, 0, 1))[0];
        await VersendenAsync(a);
        var kennung = (await SatzAsync(id)).Kennung;
        var cut = await LebenslaeufeAsync(kennung, alle: true);
        async Task ZurueckAsync()
        {
            await cut.Find("[data-aktion=vorgang-zurueck]").ClickAsync();
            await cut.WaitForElement("dialog form").SubmitAsync();
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        }
        // Nur der letzte Vorgang lässt sich zurücknehmen.
        Assert.Single(cut.FindAll("[data-aktion=vorgang-zurueck]"));
        await cut.Find("[data-aktion=vorgang-zurueck]").ClickAsync();
        await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
        Assert.Equal(2, cut.FindAll("[data-bereich=vorgang]").Count);
        await ZurueckAsync();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-bereich=vorgang]")));
        Assert.Equal(a.Id, (await SatzAsync(id)).AuftragId);
        await ZurueckAsync();
        cut.WaitForAssertion(() => Assert.DoesNotContain(kennung, cut.Markup));
    }

    [Fact]
    public async Task Link_oeffnet_den_Auftrag_auch_ausserhalb_des_Filters()
    {
        var a = await AuftragAsync(mengen: [1]);
        await _client.AendernAsync($"api/auftraege/{a.Id}", new AuftragEingabe(a.Kunde, AuftragStatus.Abgerechnet));
        Services.GetRequiredService<NavigationManager>().NavigateTo($"auftraege?auftrag={a.Id}");
        var cut = Render<Auftraege>();
        cut.WaitForAssertion(() => Assert.StartsWith(a.Nummer.ToString(), cut.Find(".app-auftrag h2").TextContent));
        Assert.Equal("gruppe-Abgeschlossen", cut.Find(".es-segmented [aria-pressed=true]").GetAttribute("name"));
    }
}
