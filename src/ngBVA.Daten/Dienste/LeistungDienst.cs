using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class LeistungDienst(BvaDbContext db)
{
    private static readonly StringComparer _deutsch = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    private async Task<Baum<AufLeistungKategorie>> BaumAsync(CancellationToken ct) => new(await db.LeistungKategorien.AsNoTracking().ToListAsync(ct));

    internal static Leistungsart Art(Baum<AufLeistungKategorie> baum, int id) => baum.Oberster(id).Leistungsart!.Value;

    internal async Task<Leistungsart> ArtAsync(int kategorieId, CancellationToken ct) => Art(await BaumAsync(ct), kategorieId);

    public async Task<List<LeistungKategorieDto>> KategorienAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var baum = await BaumAsync(ct);
        return [.. baum.Alle.Where(k => auchInaktive || k.AktivKz).OrderBy(k => k.Bezeichnung, _deutsch)
            .Select(k => new LeistungKategorieDto(k.Id, k.Bezeichnung, k.ParentId, Art(baum, k.Id), k.AktivKz))];
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es die Kategorie nicht gibt.</summary>
    public async Task<int?> KategorieSpeichernAsync(int? id, LeistungKategorieEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        // Nacheinander, sonst könnten zwei gleichzeitige Änderungen den Baum zu einem Kreis schließen.
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""LOCK TABLE "aufLeistungKategorie" IN SHARE ROW EXCLUSIVE MODE""", ct);
        var baum = await BaumAsync(ct);
        if (id is { } vorhanden && baum.Finden(vorhanden) is null)
            return null;

        Leistungsart art;
        if (e.ParentId is { } parent)
        {
            baum.EinordnungPruefen(id, parent);
            art = Art(baum, parent);
        }
        else
            art = e.Leistungsart is { } gewaehlt && Enum.IsDefined(gewaehlt) ? gewaehlt : throw new RegelverletzungException("Bitte für eine oberste Kategorie die Leistungsart wählen.");

        AufLeistungKategorie kategorie;
        if (id is { } alt)
        {
            var betroffen = baum.MitUntergeordneten(alt);
            if (Art(baum, alt) != art && await db.Leistungen.AnyAsync(l => betroffen.Contains(l.KategorieId), ct))
                throw new RegelverletzungException("Die Leistungsart kann nicht mehr geändert werden, weil es in der Kategorie schon Leistungen gibt.");
            kategorie = (await db.LeistungKategorien.FindAsync([alt], ct))!;
        }
        else
            kategorie = db.Add(new AufLeistungKategorie { Bezeichnung = bezeichnung }).Entity;
        (kategorie.Bezeichnung, kategorie.ParentId, kategorie.Leistungsart) = (bezeichnung, e.ParentId, e.ParentId is null ? art : null);
        kategorie.AktivKz = e.AktivKz ?? kategorie.AktivKz;
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return kategorie.Id;
    }

    public async Task<List<LeistungDto>> LeistungenAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var leistungen = await db.Leistungen.AsNoTracking().Where(l => auchInaktive || l.AktivKz).ToListAsync(ct);
        var baum = await BaumAsync(ct);
        return [.. leistungen.OrderBy(l => l.Bezeichnung, _deutsch).Select(l => new LeistungDto(l.Id, l.Bezeichnung, l.KategorieId, baum.Pfad(l.KategorieId),
            Art(baum, l.KategorieId), l.Preis, l.Rechnungstext, l.Lieferscheintext, l.ReparaturText, l.StuecklisteId, l.Reihenfolge, l.AktivKz, l.Kuerzel))];
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es die Leistung nicht gibt.</summary>
    public async Task<int?> LeistungSpeichernAsync(int? id, LeistungEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        PreisPruefen(e.Preis);

        var leistung = id is null ? null : await db.Leistungen.FindAsync([id], ct);
        if (id is not null && leistung is null)
            return null;
        var baum = await BaumAsync(ct);
        if (baum.Finden(e.KategorieId) is null)
            throw new RegelverletzungException("Bitte eine Kategorie wählen.");
        var (art, reparaturText, kuerzel) = (Art(baum, e.KategorieId), Text(e.ReparaturText), Kuerzel.Pruefen(e.Kuerzel));
        if (reparaturText is not null && !LeistungRegeln.MitReparaturText(art))
            throw new RegelverletzungException($"Bei der Leistungsart {art} gibt es keinen Reparatur-Text. Bitte das Feld leeren oder eine andere Kategorie wählen.");
        if (kuerzel is not null && !LeistungRegeln.MitKuerzel(art))
            throw new RegelverletzungException($"Bei der Leistungsart {art} gibt es kein Kürzel. Bitte das Feld leeren oder eine andere Kategorie wählen.");
        if (e.StuecklisteId is not null && !LeistungRegeln.MitStueckliste(art))
            throw new RegelverletzungException($"Bei der Leistungsart {art} gibt es keine Stückliste. Bitte die Auswahl entfernen oder eine andere Kategorie wählen.");
        if (leistung is not null && art != Leistungsart.Reparatur && await db.Pruefplaene.AnyAsync(p => p.LeistungId == leistung.Id, ct))
            throw new RegelverletzungException("Die Leistung hat einen Prüfplan und muss deshalb eine Reparatur bleiben.");

        leistung ??= db.Add(new AufLeistung { Bezeichnung = bezeichnung }).Entity;
        (leistung.Bezeichnung, leistung.KategorieId, leistung.Preis) = (bezeichnung, e.KategorieId, e.Preis);
        (leistung.Rechnungstext, leistung.Lieferscheintext, leistung.ReparaturText) = (Text(e.Rechnungstext), Text(e.Lieferscheintext), reparaturText);
        (leistung.StuecklisteId, leistung.Reihenfolge, leistung.Kuerzel, leistung.AktivKz) = (e.StuecklisteId, e.Reihenfolge, kuerzel, e.AktivKz ?? leistung.AktivKz);
        await db.SaveChangesAsync(ct);
        return leistung.Id;

        static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();
    }

    internal static void PreisPruefen(decimal preis)
    {
        if (preis is < 0 or > LeistungRegeln.MaxPreis)
            throw new RegelverletzungException("Der Preis muss zwischen 0 und 9.999.999,99 € liegen.");
        if (decimal.Round(preis, 2) != preis)
            throw new RegelverletzungException("Der Preis darf höchstens zwei Nachkommastellen haben.");
    }

    /// <summary>Aktive Leistungen der Kategorie und aller darunter, ohne Kategorie alle. Null, wenn es die Kategorie nicht gibt.</summary>
    public async Task<(string? Kategorie, List<PreislistePosition> Positionen)?> PreislisteAsync(int? kategorieId, CancellationToken ct = default)
    {
        var baum = await BaumAsync(ct);
        if (kategorieId is { } id && baum.Finden(id) is null)
            return null;
        var gewaehlt = kategorieId is { } k ? baum.MitUntergeordneten(k) : null;
        var leistungen = await db.Leistungen.AsNoTracking().Aktive().Where(l => gewaehlt == null || gewaehlt.Contains(l.KategorieId)).ToListAsync(ct);
        return (kategorieId is { } gesucht ? baum.Finden(gesucht)!.Bezeichnung : null,
            [.. leistungen.OrderBy(l => l.Reihenfolge ?? int.MaxValue).ThenBy(l => l.Bezeichnung, _deutsch)
                .Select(l => new PreislistePosition(l.Bezeichnung, baum.Finden(l.KategorieId)!.Bezeichnung, l.ReparaturText, l.Preis))]);
    }
}
