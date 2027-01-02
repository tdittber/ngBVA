using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ngBVA.Web.Components.Seiten;

namespace ngBVA.Web.Tests;

public class PruefplanTests : BunitContext, IClassFixture<ServiceFixture>, IAsyncLifetime
{
    private readonly ServiceClient _client;
    private int _volt;

    public PruefplanTests(ServiceFixture fixture)
    {
        _client = fixture.Client;
        Services.AddSingleton(_client);
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection().Build());
        Services.AddScoped<Sitzung>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        DefaultWaitTimeout = TimeSpan.FromSeconds(5);
    }

    public async Task InitializeAsync() => _volt = await _client.AnlegenAsync(
        $"api/einheitkataloge/{await _client.AnlegenAsync("api/einheitkataloge", new StammEingabe(Name("K")))}/einheiten", new EinheitEingabe("V", 1));

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    private static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";
    private Task<int> LeistungAsync(string name) => _client.AnlegenAsync("api/leistungen", new LeistungEingabe(name, 1, 195));
    private async Task<List<PruefschrittDto>> SchritteAsync(int leistung) => (await _client.HolenAsync<PruefplanDetail>($"api/pruefplaene/{leistung}")).Schritte;

    private async Task<IRenderedComponent<Pruefplanung>> SeiteAsync(string leistung)
    {
        var cut = Render<Pruefplanung>();
        cut.WaitForElement(".app-teile tbody tr");
        await cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(leistung)).ClickAsync();
        cut.WaitForElement("[data-bereich=schritte]");
        return cut;
    }

    private async Task<(IRenderedComponent<Pruefplanung> Seite, int Leistung)> NeuerPlanAsync(params string[] schritte)
    {
        var name = Name("L");
        var id = await LeistungAsync(name);
        foreach (var schritt in schritte)
            await _client.AnlegenAsync($"api/pruefplaene/{id}/schritte", new PruefschrittEingabe(schritt, Pruefart.Attributiv, "test"));
        Services.GetRequiredService<Sitzung>().Benutzer = "td";
        return (await SeiteAsync(name), id);
    }

    private static IElement SchrittZeile(IRenderedComponent<Pruefplanung> cut, string name) =>
        cut.FindAll("[data-bereich=schritte] tbody tr").Single(z => z.Children[1].TextContent.Trim() == name);

    private static async Task SchrittFelderAsync(IRenderedComponent<Pruefplanung> cut, params (string Feld, object Wert)[] felder)
    {
        foreach (var (feld, wert) in felder)
            await cut.Find($"[data-bereich=schritt] [name={feld}]").ChangeAsync(wert);
    }

    private static async Task HochladenAsync(IRenderedComponent<Pruefplanung> cut, string bereich, string name)
    {
        await cut.Find($"[data-bereich={bereich}] [data-aktion=pdf-neu]").ClickAsync();
        cut.WaitForElement("dialog input[type=file]");
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([.. "%PDF-1.7"u8], $"{name}.pdf"));
        await cut.Find("dialog form").SubmitAsync();
    }

    [Fact]
    public async Task Liste_zeigt_auch_Leistungen_ohne_Pruefplan()
    {
        var (mit, ohne) = (Name("Mit"), Name("Ohne"));
        await _client.AendernAsync($"api/pruefplaene/{await LeistungAsync(mit)}", new PruefplanEingabe(true, "td"));
        await LeistungAsync(ohne);
        var cut = Render<Pruefplanung>();
        cut.WaitForElement(".app-teile tbody tr");
        string[] Zellen(string name) => [.. cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(name)).Children.Take(4).Select(c => c.TextContent.Trim())];
        Assert.Equal([mit, "0", "ja"], Zellen(mit)[..3]);
        Assert.EndsWith(", td", Zellen(mit)[3]);
        Assert.Equal([ohne, "–", "", ""], Zellen(ohne));
        Assert.Empty(cut.FindAll("[data-aktion=neu]"));
    }

    [Fact]
    public async Task Kopf_wird_mit_Benutzer_gespeichert()
    {
        var name = Name("L");
        var id = await LeistungAsync(name);
        var cut = await SeiteAsync(name);
        bool Gesperrt() => cut.Find("[data-aktion=speichern]").HasAttribute("disabled");
        // Nur der Name ist keine Änderung am Prüfplan.
        await cut.Find("[name=benutzer]").ChangeAsync("td");
        Assert.True(Gesperrt());
        await cut.Find("[name=eingangspruefung]").ChangeAsync(true);
        Assert.False(Gesperrt());
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains(", td", cut.Find(".app-pruefplan > .app-detail-kopf").TextContent));
        Assert.True(Gesperrt());
        Assert.Equal("td", Services.GetRequiredService<Sitzung>().Benutzer);
        Assert.True((await _client.HolenAsync<List<PruefplanDto>>("api/pruefplaene")).Single(p => p.LeistungId == id).EingangspruefungKz);
    }

    [Fact]
    public async Task Messender_Schritt_mit_Komma_oder_Punkt()
    {
        var (cut, id) = await NeuerPlanAsync();
        Assert.Empty(cut.FindAll("[name=untere-grenze]"));
        await SchrittFelderAsync(cut, ("bezeichnung", "Versorgung"), ("art", "Messend"), ("untere-grenze", "abc"), ("einheit", _volt.ToString()));
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("keine Zahl", cut.Find("[role=alert]").TextContent));
        Assert.Empty(await SchritteAsync(id));

        await SchrittFelderAsync(cut, ("untere-grenze", "23,5"), ("obere-grenze", "24.5"));
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Contains("23,5", SchrittZeile(cut, "Versorgung").TextContent));
        var schritt = Assert.Single(await SchritteAsync(id));
        Assert.Equal((23.5m, 24.5m, _volt), (schritt.UntereGrenze!.Value, schritt.ObereGrenze!.Value, schritt.EinheitId!.Value));
        // Danach ist das Formular leer für den nächsten Schritt.
        Assert.Equal("", cut.Find("[name=bezeichnung]").GetAttribute("value") ?? "");

        // Der Wechsel zu attributiv leert Grenzen und Einheit.
        await SchrittZeile(cut, "Versorgung").ClickAsync();
        await SchrittFelderAsync(cut, ("art", "Attributiv"));
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.DoesNotContain("23,5", cut.Find("[data-bereich=schritte]").TextContent));
        Assert.Null((await SchritteAsync(id))[0].EinheitId);
    }

    [Fact]
    public async Task Hinzufuegen_ist_erst_nach_einer_Eingabe_frei()
    {
        var (cut, _) = await NeuerPlanAsync("A");
        bool Gesperrt() => cut.Find("[data-aktion=schritt-speichern]").HasAttribute("disabled");
        Assert.True(Gesperrt());
        // Schon das Tippen zählt, nicht erst das Verlassen des Felds.
        await cut.Find("[data-bereich=schritt]").InputAsync("B");
        Assert.False(Gesperrt());
        await SchrittFelderAsync(cut, ("bezeichnung", "B"));
        await cut.Find("[data-bereich=schritt]").FocusOutAsync();
        Assert.False(Gesperrt());
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => SchrittZeile(cut, "B"));
        // Das Formular ist wieder leer.
        cut.WaitForAssertion(() => Assert.True(Gesperrt()));
    }

    [Fact]
    public async Task Uebernehmen_ist_erst_nach_einer_Aenderung_frei()
    {
        var (cut, id) = await NeuerPlanAsync("A");
        bool Gesperrt() => cut.Find("[data-aktion=schritt-speichern]").HasAttribute("disabled");
        await SchrittZeile(cut, "A").ClickAsync();
        Assert.Equal("Übernehmen", cut.Find("[data-aktion=schritt-speichern]").TextContent);
        Assert.True(Gesperrt());
        await SchrittFelderAsync(cut, ("vorgabe", "Sichtprüfung"));
        Assert.False(Gesperrt());
        // Zurück auf den gespeicherten Stand ist keine Änderung.
        await SchrittFelderAsync(cut, ("vorgabe", ""));
        Assert.True(Gesperrt());
        await SchrittFelderAsync(cut, ("vorgabe", "Sichtprüfung"));
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.True(Gesperrt()));
        Assert.Equal("Sichtprüfung", (await SchritteAsync(id))[0].Vorgabe);
    }

    [Fact]
    public async Task Begonnener_Schritt_geht_nicht_ohne_Rueckfrage_verloren()
    {
        var (cut, id) = await NeuerPlanAsync("A", "B");
        await SchrittZeile(cut, "A").ClickAsync();
        await SchrittFelderAsync(cut, ("bezeichnung", "Geändert"));
        // Der begonnene Schritt schaltet das Speichern des Kopfes nicht frei.
        Assert.True(cut.Find("[data-aktion=speichern]").HasAttribute("disabled"));
        await SchrittZeile(cut, "B").ClickAsync();
        await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
        Assert.Equal("Geändert", cut.Find("[name=bezeichnung]").GetAttribute("value"));
        Services.GetRequiredService<NavigationManager>().NavigateTo("leistungen");
        await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
        await SchrittZeile(cut, "B").ClickAsync();
        await cut.WaitForElement("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.Equal("B", cut.Find("[name=bezeichnung]").GetAttribute("value")));
        Assert.Equal(["A", "B"], (await SchritteAsync(id)).Select(s => s.Bezeichnung));

        // Geänderte Kopfdaten bleiben beim Wechsel stehen, also keine Frage.
        await cut.Find("[name=eingangspruefung]").ChangeAsync(true);
        await SchrittZeile(cut, "A").ClickAsync();
        Assert.Empty(cut.FindAll("dialog"));
        Assert.True(cut.Find("[name=eingangspruefung]").HasAttribute("checked"));
    }

    [Fact]
    public async Task Schritt_verschieben_deaktivieren_und_wieder_aktivieren()
    {
        var (cut, id) = await NeuerPlanAsync("A", "B");
        string Folge() => string.Concat(cut.FindAll("[data-bereich=schritte] tbody tr").Select(z => z.Children[1].TextContent.Trim()));
        await SchrittZeile(cut, "B").ClickAsync();
        Assert.True(cut.Find("[data-aktion=schritt-runter]").HasAttribute("disabled"));
        await cut.Find("[data-aktion=schritt-hoch]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal("BA", Folge()));
        Assert.True(cut.Find("[data-aktion=schritt-hoch]").HasAttribute("disabled"));
        await cut.Find("[data-aktion=schritt-aktiv]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Equal("A", Folge()));
        await cut.Find("[name=auch-inaktive-schritte]").ChangeAsync(true);
        Assert.Equal("AB", Folge());
        await SchrittZeile(cut, "B").ClickAsync();
        await cut.Find("[data-aktion=schritt-aktiv]").ClickAsync();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[name=auch-inaktive-schritte]")));
        Assert.All(await SchritteAsync(id), s => Assert.True(s.AktivKz));
    }

    [Fact]
    public async Task Einheit_eines_inaktiven_Katalogs_bleibt_erhalten()
    {
        var (katalog, name) = (await _client.AnlegenAsync("api/einheitkataloge", new StammEingabe(Name("K"))), Name("L"));
        var einheit = await _client.AnlegenAsync($"api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("bar", 1));
        var id = await LeistungAsync(name);
        await _client.AnlegenAsync($"api/pruefplaene/{id}/schritte", new PruefschrittEingabe("Druck", Pruefart.Messend, "td", null, 1, 2, einheit));
        await _client.AendernAsync($"api/einheitkataloge/{katalog}", new StammEingabe((await _client.HolenAsync<List<StammDto>>("api/einheitkataloge")).Single(k => k.Id == katalog).Bezeichnung, false));
        Services.GetRequiredService<Sitzung>().Benutzer = "td";
        var cut = await SeiteAsync(name);
        await SchrittZeile(cut, "Druck").ClickAsync();
        Assert.Equal(einheit.ToString(), cut.Find("[name=einheit] option[selected]").GetAttribute("value"));
        await SchrittFelderAsync(cut, ("bezeichnung", "Druck 2"));
        await cut.Find("[data-bereich=schritt]").SubmitAsync();
        cut.WaitForAssertion(() => SchrittZeile(cut, "Druck 2"));
        Assert.Equal(einheit, (await SchritteAsync(id))[0].EinheitId);
    }

    [Fact]
    public async Task Begonnener_Schritt_bleibt_auch_wenn_die_Leistung_aus_der_Liste_faellt()
    {
        var (cut, id) = await NeuerPlanAsync("A");
        await SchrittFelderAsync(cut, ("bezeichnung", "Begonnen"));
        // Inzwischen deaktiviert jemand die Leistung, das Speichern des Kopfes lädt die Liste neu.
        await _client.AendernAsync($"api/leistungen/{id}", new LeistungEingabe(Name("L"), 1, 195, AktivKz: false));
        await cut.Find("[name=eingangspruefung]").ChangeAsync(true);
        await cut.Find("[data-bereich=kopf]").SubmitAsync();
        cut.WaitForAssertion(() => Assert.DoesNotContain(cut.FindAll(".app-teile tbody tr"), z => z.ClassList.Contains("app-gewaehlt")));
        Assert.Equal("Begonnen", cut.Find("[data-bereich=schritt] [name=bezeichnung]").GetAttribute("value"));
    }

    [Fact]
    public async Task Aenderungen_anderer_werden_uebernommen_und_nicht_zurueckgesetzt()
    {
        var (cut, id) = await NeuerPlanAsync("A", "B");
        var a = (await SchritteAsync(id))[0];
        await SchrittZeile(cut, "A").ClickAsync();
        await _client.AendernAsync($"api/pruefplaene/{id}", new PruefplanEingabe(true, "andere"));
        await _client.AendernAsync($"api/pruefplaene/{id}/schritte/{a.Id}", new PruefschrittEingabe("A", Pruefart.Attributiv, "andere", "Neue Vorgabe"));
        await cut.Find("[data-aktion=schritt-runter]").ClickAsync();
        cut.WaitForAssertion(() => Assert.True(cut.Find("[name=eingangspruefung]").HasAttribute("checked")));
        Assert.True(cut.Find("[data-aktion=speichern]").HasAttribute("disabled"));
        Assert.Equal("Neue Vorgabe", cut.Find("[name=vorgabe]").GetAttribute("value"));
    }

    [Fact]
    public async Task Schritt_waehrend_der_Kopf_speichert_erscheint_in_der_Liste()
    {
        var (cut, _) = await NeuerPlanAsync("A");
        foreach (var name in new[] { "B", "C", "D" })
        {
            await cut.Find("[name=eingangspruefung]").ChangeAsync(name != "C");
            await SchrittFelderAsync(cut, ("bezeichnung", name));
            await Task.WhenAll(cut.Find("[data-bereich=kopf]").SubmitAsync(), cut.Find("[data-bereich=schritt]").SubmitAsync());
            cut.WaitForAssertion(() => SchrittZeile(cut, name));
        }
    }

    [Fact]
    public async Task Dokumente_an_Plan_und_Schritt()
    {
        var (cut, id) = await NeuerPlanAsync("Sicht");
        Assert.Empty(cut.FindAll("[data-bereich=schritt-dokumente]"));
        await SchrittZeile(cut, "Sicht").ClickAsync();
        foreach (var (bereich, name) in new[] { ("plan-dokumente", "Übersicht"), ("schritt-dokumente", "Anweisung") })
        {
            await HochladenAsync(cut, bereich, name);
            cut.WaitForAssertion(() => Assert.Contains(name, cut.Find($"[data-bereich={bereich}]").TextContent));
        }
        Assert.Equal("1", SchrittZeile(cut, "Sicht").Children[6].TextContent.Trim());
        await cut.Find("[data-bereich=schritt-dokumente] [data-aktion=dokument-entfernen]").ClickAsync();
        await cut.Find("dialog form").SubmitAsync();
        cut.WaitForAssertion(() => Assert.DoesNotContain("Anweisung", cut.Find("[data-bereich=schritt-dokumente]").TextContent));
    }

    [Fact]
    public async Task Ohne_Pruefplan_gibt_es_noch_keine_Dokumente()
    {
        var name = Name("L");
        await LeistungAsync(name);
        Assert.Empty((await SeiteAsync(name)).FindAll("[data-bereich=plan-dokumente]"));
    }
}
