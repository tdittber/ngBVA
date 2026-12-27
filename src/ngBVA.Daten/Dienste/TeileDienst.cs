using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Filter für ein Merkmal. Alle gesetzten Angaben müssen zutreffen.</summary>
public record MerkmalFilter(int MerkmalId, decimal? Von = null, decimal? Bis = null, string? Text = null, int[]? MerkmalWertIds = null);

/// <summary>Eine Familie schließt ihre untergeordneten Familien ein.</summary>
public record TeileSuche(string? Text = null, int? FamilieId = null, MerkmalFilter[]? Merkmale = null,
    bool AuchInaktive = false, int Seite = 1, int SeitenGroesse = 50);

public record TeilZeile(int Id, string Bezeichnung, string? Beschreibung, int FamilieId, string Familie,
    decimal Bestand, decimal MinBestand, decimal MaxBestand, bool Mangel, bool AktivKz);
public record TeileSeite(int Gesamt, List<TeilZeile> Zeilen);

public record TeilMerkmalZeile(int MerkmalId, string Merkmal, string? Einheit, decimal? Zahl, string? Text, int? MerkmalWertId, string? Katalogwert);
public record TeilBestandZeile(int LagerortId, string Lagerort, decimal Menge);
public record TeilLieferantZeile(int Id, int LieferantId, string Lieferant, string? Artikelnummer, decimal Einzelpreis);
public record TeilDetail(TeilZeile Teil, List<TeilMerkmalZeile> Merkmale, List<TeilBestandZeile> Bestaende, List<TeilLieferantZeile> Lieferanten);

public record Verfuegbarkeit(int TeilId, string Teil, decimal Benoetigt, decimal Bestand, decimal Fehlt);

public class TeileDienst(BvaDbContext db, FamilieDienst familien)
{
    public async Task<TeileSeite> SuchenAsync(TeileSuche suche, CancellationToken ct = default)
    {
        var teile = suche.AuchInaktive ? db.Teile : db.Teile.Aktive();

        if (!string.IsNullOrWhiteSpace(suche.Text))
        {
            var muster = Suchmuster(suche.Text);
            teile = teile.Where(t => EF.Functions.ILike(t.Bezeichnung, muster, "\\") || EF.Functions.ILike(t.Beschreibung!, muster, "\\"));
        }
        if (suche.FamilieId is { } familieId)
        {
            var ids = await familien.MitUntergeordnetenAsync(familieId, ct);
            teile = teile.Where(t => ids.Contains(t.FamilieId));
        }
        foreach (var f in suche.Merkmale ?? [])
        {
            var text = string.IsNullOrWhiteSpace(f.Text) ? null : Suchmuster(f.Text);
            var werte = f.MerkmalWertIds is { Length: > 0 } ? f.MerkmalWertIds : null;
            var werteAlsListe = werte ?? [];
            teile = teile.Where(t => t.Merkmale.Any(m => m.MerkmalId == f.MerkmalId
                && (f.Von == null || m.WertZahl >= f.Von)
                && (f.Bis == null || m.WertZahl <= f.Bis)
                && (text == null || EF.Functions.ILike(m.WertText!, text, "\\"))
                && (werte == null || werteAlsListe.Contains(m.MerkmalWertId!.Value))));
        }

        var groesse = Math.Clamp(suche.SeitenGroesse, 1, 500);
        var gesamt = await teile.CountAsync(ct);
        var zeilen = await Zeilen(teile.OrderBy(t => t.Bezeichnung).Skip((Math.Max(suche.Seite, 1) - 1) * groesse).Take(groesse)).ToListAsync(ct);
        return new(gesamt, zeilen);
    }

    public async Task<TeilDetail?> DetailAsync(int teilId, CancellationToken ct = default)
    {
        var teil = await Zeilen(db.Teile.Where(t => t.Id == teilId)).SingleOrDefaultAsync(ct);
        if (teil is null)
            return null;

        var merkmale = await db.TeilMerkmale.Where(m => m.TeilId == teilId && m.Merkmal.AktivKz)
            .OrderBy(m => m.Merkmal.Bezeichnung)
            .Select(m => new TeilMerkmalZeile(m.MerkmalId, m.Merkmal.Bezeichnung, m.Merkmal.Einheit, m.WertZahl, m.WertText, m.MerkmalWertId, m.MerkmalWert!.Wert))
            .ToListAsync(ct);

        var mengen = (await db.BestandJeLagerortAsync(teilId, ct)).Where(b => b.Menge != 0).ToDictionary(b => b.LagerortId, b => b.Menge);
        var bestaende = (await db.Lagerorte.Where(l => mengen.Keys.Contains(l.Id)).OrderBy(l => l.Bezeichnung).ToListAsync(ct))
            .Select(l => new TeilBestandZeile(l.Id, l.Bezeichnung, mengen[l.Id])).ToList();

        var lieferanten = await db.LieferantTeile.Where(l => l.TeilId == teilId && l.Lieferant.AktivKz)
            .OrderBy(l => l.Einzelpreis)
            .Select(l => new TeilLieferantZeile(l.Id, l.LieferantId, l.Lieferant.Name, l.Artikelnummer, l.Einzelpreis))
            .ToListAsync(ct);

        return new(teil, merkmale, bestaende, lieferanten);
    }

    /// <summary>Bedarf einer Stückliste gegen den Gesamtbestand. Null, wenn es die Stückliste nicht gibt.</summary>
    public async Task<List<Verfuegbarkeit>?> VerfuegbarkeitAsync(int stuecklisteId, int anzahl = 1, CancellationToken ct = default)
    {
        if (anzahl < 1)
            throw new RegelverletzungException("Die Anzahl muss mindestens 1 sein.");
        if (!await db.Stuecklisten.AnyAsync(s => s.Id == stuecklisteId, ct))
            return null;

        var bedarf = await db.StuecklistePositionen.Where(p => p.StuecklisteId == stuecklisteId)
            .GroupBy(p => p.TeilId).Select(g => new { TeilId = g.Key, Menge = g.Sum(p => p.Menge) })
            .ToDictionaryAsync(x => x.TeilId, x => x.Menge * anzahl, ct);
        return (await Zeilen(db.Teile.Where(t => bedarf.Keys.Contains(t.Id)).OrderBy(t => t.Bezeichnung)).ToListAsync(ct))
            .Select(t => new Verfuegbarkeit(t.Id, t.Bezeichnung, bedarf[t.Id], t.Bestand, Math.Max(0, bedarf[t.Id] - t.Bestand)))
            .ToList();
    }

    private IQueryable<TeilZeile> Zeilen(IQueryable<TeiTeil> teile) =>
        teile.Select(t => new { Teil = t, Familie = t.Familie.Bezeichnung,
                Bestand = db.Buchungen.Where(b => b.TeilId == t.Id).Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge) })
            .Select(x => new TeilZeile(x.Teil.Id, x.Teil.Bezeichnung, x.Teil.Beschreibung, x.Teil.FamilieId, x.Familie,
                x.Bestand, x.Teil.MinBestand, x.Teil.MaxBestand, x.Bestand < x.Teil.MinBestand, x.Teil.AktivKz));

    /// <summary>Teiltextsuche, bei der %, _ und \ als normale Zeichen gelten.</summary>
    public static string Suchmuster(string text) =>
        "%" + text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
