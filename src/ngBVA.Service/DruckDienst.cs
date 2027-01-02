using Microsoft.AspNetCore.Components;
using ngBVA.Daten;
using ngBVA.Daten.Dienste;
using ngBVA.Druck;

namespace ngBVA.Service;

/// <summary>Stellt die Daten druckbarer Dokumente zusammen und erzeugt das PDF. Null, wenn es den Datensatz nicht gibt.</summary>
public class DruckDienst(StuecklisteDienst stuecklisten, LeistungDienst leistungen, DrucklayoutDienst layouts, DokumentDienst dokumente, LebenslaufDienst lebenslaeufe, Vorlagen vorlagen, GotenbergClient gotenberg)
{
    public record Pdf(byte[] Inhalt, string Name);

    public async Task<Pdf?> StuecklisteAsync(int id, CancellationToken ct = default)
    {
        var kopf = await stuecklisten.HolenAsync(id, ct);
        if (kopf is null)
            return null;
        var positionen = await stuecklisten.DruckpositionenAsync(id, ct);
        if (positionen.Count == 0)
            throw new RegelverletzungException("Die Stückliste enthält noch keine Teile.");
        return await StuecklisteAsync(kopf, positionen, await layouts.FuerAsync(DruckDokument.Stueckliste, ct), ct);
    }

    /// <summary>Ohne Kategorie stehen alle aktiven Leistungen auf der Preisliste.</summary>
    public async Task<Pdf?> PreislisteAsync(int? kategorieId, CancellationToken ct = default)
    {
        if (await leistungen.PreislisteAsync(kategorieId, ct) is not var (kategorie, positionen))
            return null;
        if (positionen.Count == 0)
            throw new RegelverletzungException("Für diese Auswahl gibt es keine aktiven Leistungen.");
        return await PreislisteAsync(kategorie ?? "", positionen, await layouts.FuerAsync(DruckDokument.Preisliste, ct), ct);
    }

    /// <summary>Codes aller Komponenten eines Auftrags oder einzelner Lebensläufe, zum Aufkleben.</summary>
    public async Task<Pdf> CodesAsync(int? auftragId, int[] ids, CancellationToken ct = default)
    {
        var kennungen = await lebenslaeufe.KennungenAsync(auftragId, ids, ct);
        if (kennungen.Count == 0)
            throw new RegelverletzungException("Hier gibt es noch keine Codes.");
        var titel = kennungen.Count == 1 ? $"Code {kennungen[0]}" : "Codes";
        return new(await gotenberg.AlsPdfAsync(await vorlagen.OhneRahmenAsync<CodesInhalt>(titel, new() { [nameof(CodesInhalt.Kennungen)] = kennungen }), ct), $"{titel}.pdf");
    }

    /// <summary>Beispiel mit erfundenen Daten, auch für inaktive Layouts.</summary>
    public async Task<Pdf?> VorschauAsync(int layoutId, CancellationToken ct = default)
    {
        if (await layouts.HolenAsync(layoutId, ct) is not { } layout)
            return null;
        if (layout.Dokument == DruckDokument.Preisliste)
            return await PreislisteAsync("Beispiel", [.. Enumerable.Range(1, 40).Select(i => new PreislistePosition($"Beispielkarte {i}", "Beispiel",
                "Vorschau mit erfundenen Daten; Tausch der Verschleißteile, abschließend im Prüffeld getestet.", 100 + i))], layout, ct);
        var kopf = new StuecklisteDto(0, "Beispiel", "Vorschau mit erfundenen Daten", true, null, "Reparatur", DateTime.UtcNow);
        var positionen = Enumerable.Range(1, 40).Select(i => new DruckPosition($"C{i}", "Beispielteil", "Elko 100 µF", ["Lagerort A", "Lagerort B"], 2, i > 30 ? "Beispielfehler" : null)).ToList();
        return await StuecklisteAsync(kopf, positionen, layout, ct);
    }

    private Task<Pdf> StuecklisteAsync(StuecklisteDto kopf, List<DruckPosition> positionen, DrucklayoutDto layout, CancellationToken ct) =>
        ErzeugenAsync<StuecklisteInhalt>(DruckTexte.Titel(DruckDokument.Stueckliste), kopf.Bezeichnung, layout,
            new() { [nameof(StuecklisteInhalt.Kopf)] = kopf, [nameof(StuecklisteInhalt.Positionen)] = positionen }, ct);

    private Task<Pdf> PreislisteAsync(string kategorie, List<PreislistePosition> positionen, DrucklayoutDto layout, CancellationToken ct) =>
        ErzeugenAsync<PreislisteInhalt>(DruckTexte.Titel(DruckDokument.Preisliste), kategorie, layout, new() { [nameof(PreislisteInhalt.Positionen)] = positionen }, ct);

    private async Task<Pdf> ErzeugenAsync<TInhalt>(string titel, string bezeichnung, DrucklayoutDto layout, Dictionary<string, object> parameter, CancellationToken ct)
        where TInhalt : IComponent
    {
        string? logo = null;
        if (layout.LogoId is { } logoId && await dokumente.DateiAsync(logoId, ct) is { } datei)
            logo = $"data:{datei.Typ};base64,{Convert.ToBase64String(await File.ReadAllBytesAsync(datei.Datei, ct))}";
        var html = await vorlagen.ErzeugenAsync<TInhalt>(new(titel, bezeichnung, DateTime.UtcNow), layout, logo, parameter);
        return new(await gotenberg.AlsPdfAsync(html, ct), $"{$"{titel} {bezeichnung}".Trim()}.pdf");
    }
}
