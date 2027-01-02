using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

namespace ngBVA.Druck;

/// <summary>HTML für Inhalt, Kopf und Fuß, dazu die Seitenränder in mm. Kopf und Fuß können fehlen.</summary>
public record DruckHtml(string Inhalt, string? Kopf, string? Fuss, decimal RandOben, decimal RandUnten, decimal RandSeiten = 15);

/// <summary>Angaben für die Platzhalter.</summary>
public record DruckAngaben(string Titel, string Bezeichnung, DateTime Utc);

/// <summary>Kopf, der nur auf der ersten Seite steht. Das Logo ist eine data-Adresse.</summary>
public record Briefkopf(string? Logo, string Links, string Mitte, string Rechts);

public class Vorlagen(IServiceProvider dienste, ILoggerFactory protokoll)
{
    private const decimal ZeilenHoehe = 4.2m;
    private const decimal LogoHoehe = 13;
    // Abstand zum Blattrand, Linie und Abstand zum Inhalt.
    private const decimal Zuschlag = 14;
    // So viele Zeichen passen etwa in ein Drittel der Breite.
    private const int ZeichenJeZeile = 30;

    internal static readonly string Css = CssLesen();

    /// <summary>Setzt den Inhalt eines Dokuments in das Layout. Das Logo ist eine data-Adresse, damit beim Umwandeln nichts nachgeladen wird.</summary>
    public async Task<DruckHtml> ErzeugenAsync<TInhalt>(DruckAngaben angaben, DrucklayoutDto layout, string? logo, Dictionary<string, object> parameter)
        where TInhalt : IComponent
    {
        string Text(string? text) => Ausfuellen(text, angaben);
        var kopf = (Links: Text(layout.KopfLinks), Mitte: Text(layout.KopfMitte), Rechts: Text(layout.KopfRechts));
        var fuss = (Links: Text(layout.FussLinks), Mitte: Text(layout.FussMitte), Rechts: Text(layout.FussRechts));

        await using var renderer = new HtmlRenderer(dienste, protokoll);
        Task<string> Html<T>(Dictionary<string, object?> werte) where T : IComponent => renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(werte))).ToHtmlString());
        Task<string> Rand((string Links, string Mitte, string Rechts) f, bool istKopf) => Html<Randseite>(new()
        {
            [nameof(Randseite.Kopf)] = istKopf, [nameof(Randseite.Leer)] = istKopf && layout.KopfErsteSeiteKz, [nameof(Randseite.Logo)] = istKopf ? logo : null,
            [nameof(Randseite.Links)] = f.Links, [nameof(Randseite.Mitte)] = f.Mitte, [nameof(Randseite.Rechts)] = f.Rechts,
        });

        return new(
            await Html<Grundseite>(new()
            {
                [nameof(Grundseite.Titel)] = $"{angaben.Titel} {angaben.Bezeichnung}".Trim(),
                [nameof(Grundseite.Briefkopf)] = layout.KopfErsteSeiteKz ? new Briefkopf(logo, kopf.Links, kopf.Mitte, kopf.Rechts) : null,
                [nameof(Grundseite.Inhalt)] = typeof(TInhalt), [nameof(Grundseite.Parameter)] = parameter,
            }),
            await Rand(kopf, true), await Rand(fuss, false),
            layout.KopfErsteSeiteKz ? Zuschlag : Zuschlag + Math.Max(Hoehe(kopf.Links) + (logo is null ? 0 : LogoHoehe), Math.Max(Hoehe(kopf.Mitte), Hoehe(kopf.Rechts))),
            Zuschlag + Math.Max(Hoehe(fuss.Links), Math.Max(Hoehe(fuss.Mitte), Hoehe(fuss.Rechts))));
    }

    /// <summary>Nur der Inhalt auf dem ganzen Blatt, ohne Layout und Ränder.</summary>
    public async Task<DruckHtml> OhneRahmenAsync<TInhalt>(string titel, Dictionary<string, object> parameter) where TInhalt : IComponent
    {
        await using var renderer = new HtmlRenderer(dienste, protokoll);
        var werte = new Dictionary<string, object?> { [nameof(Grundseite.Titel)] = titel, [nameof(Grundseite.Inhalt)] = typeof(TInhalt), [nameof(Grundseite.Parameter)] = parameter };
        var inhalt = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<Grundseite>(ParameterView.FromDictionary(werte))).ToHtmlString());
        return new(inhalt, null, null, 0, 0, 0);
    }

    /// <summary>Ersetzt alles außer {Seite} und {Seiten}. In einem Durchgang, damit Klammern in einer Bezeichnung Text bleiben.</summary>
    private static string Ausfuellen(string? text, DruckAngaben angaben)
    {
        var zeitpunkt = Zeit.Anzeigen(angaben.Utc).Split(' ');
        return System.Text.RegularExpressions.Regex.Replace(text ?? "", @"\{(\w+)\}", m => m.Groups[1].Value switch
        {
            "Titel" => angaben.Titel,
            "Bezeichnung" => angaben.Bezeichnung,
            "Datum" => zeitpunkt[0],
            "Uhrzeit" => zeitpunkt[1],
            "Monat" => Zeit.Monat(angaben.Utc),
            _ => m.Value,
        });
    }

    private static decimal Hoehe(string text) =>
        text.Length == 0 ? 0 : text.Split('\n').Sum(z => Math.Max(1, (z.Length + ZeichenJeZeile - 1) / ZeichenJeZeile)) * ZeilenHoehe;

    private static string CssLesen()
    {
        using var quelle = new StreamReader(typeof(Vorlagen).Assembly.GetManifestResourceStream("druck.css")!);
        return quelle.ReadToEnd();
    }
}
