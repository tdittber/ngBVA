using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class TeileDienst(BvaDbContext db, FamilieDienst familien, MerkmalDienst merkmalDienst)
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
            // In der Basiseinheit vergleichen, damit 1000 nF und 1 µF gleich sind.
            var faktor = f.EinheitId is null ? 1 : await db.Einheiten.Where(e => e.Id == f.EinheitId).Select(e => (decimal?)e.Faktor).SingleOrDefaultAsync(ct)
                ?? throw new RegelverletzungException($"Einheit {f.EinheitId} ist nicht vorhanden.");
            var (von, bis) = (f.Von * faktor, f.Bis * faktor);
            var text = string.IsNullOrWhiteSpace(f.Text) ? null : Suchmuster(f.Text);
            var werte = f.MerkmalWertIds is { Length: > 0 } ? f.MerkmalWertIds : null;
            var werteAlsListe = werte ?? [];
            teile = teile.Where(t => t.Merkmale.Any(m => m.MerkmalId == f.MerkmalId
                && (von == null || m.WertZahl * (m.Einheit == null ? 1 : m.Einheit.Faktor) >= von)
                && (bis == null || m.WertZahl * (m.Einheit == null ? 1 : m.Einheit.Faktor) <= bis)
                && (text == null || EF.Functions.ILike(m.WertText!, text, "\\"))
                && (werte == null || werteAlsListe.Contains(m.MerkmalWertId!.Value))));
        }

        var groesse = Math.Clamp(suche.SeitenGroesse, 1, 500);
        var gesamt = await teile.CountAsync(ct);
        var zeilen = await Sortieren(MitBestand(teile), suche.Sortierung, suche.Absteigend)
            .Skip((Math.Max(suche.Seite, 1) - 1) * groesse).Take(groesse).Select(AlsZeile).ToListAsync(ct);
        return new(gesamt, zeilen);
    }

    public async Task<TeilDetail?> DetailAsync(int teilId, CancellationToken ct = default)
    {
        var teil = await Zeilen(db.Teile.Where(t => t.Id == teilId)).SingleOrDefaultAsync(ct);
        if (teil is null)
            return null;

        var merkmale = await db.TeilMerkmale.Where(m => m.TeilId == teilId && m.Merkmal.AktivKz)
            .OrderBy(m => m.Merkmal.Bezeichnung)
            .Select(m => new TeilMerkmalZeile(m.MerkmalId, m.Merkmal.Bezeichnung, m.Einheit!.Bezeichnung, m.EinheitId, m.WertZahl, m.WertText, m.MerkmalWertId, m.MerkmalWert!.Wert))
            .ToListAsync(ct);
        // Wie in der Familie. Merkmale, die nicht mehr zur Familie gehören, stehen am Ende.
        var reihenfolge = (await merkmalDienst.MerkmaleDerFamilieAsync(teil.FamilieId, ct)).ConvertAll(m => m.Id);
        merkmale = [.. merkmale.OrderBy(m => reihenfolge.IndexOf(m.MerkmalId) is >= 0 and var stelle ? stelle : int.MaxValue)];

        var mengen = (await db.BestandJeLagerortAsync(teilId, ct)).Where(b => b.Menge != 0).ToDictionary(b => b.LagerortId, b => b.Menge);
        var bestaende = (await db.Lagerorte.Where(l => mengen.Keys.Contains(l.Id)).OrderBy(l => l.Bezeichnung).ToListAsync(ct))
            .Select(l => new TeilBestandZeile(l.Id, l.Bezeichnung, mengen[l.Id])).ToList();

        var lieferanten = await db.LieferantTeile.Where(l => l.TeilId == teilId && l.Lieferant.AktivKz)
            .OrderBy(l => l.Einzelpreis)
            .Select(l => new TeilLieferantZeile(l.Id, l.LieferantId, l.Lieferant.Name, l.Artikelnummer, l.Einzelpreis))
            .ToListAsync(ct);

        var stuecklisten = await db.StuecklistePositionen.Where(p => p.TeilId == teilId && p.Stueckliste.AktivKz)
            .OrderBy(p => p.Stueckliste.Bezeichnung).ThenBy(p => p.Position)
            .Select(p => new TeilStuecklisteZeile(p.Id, p.StuecklisteId, p.Stueckliste.Bezeichnung, p.Menge, p.Position, p.Variante))
            .ToListAsync(ct);

        var dokumente = await db.DokumentZuordnungen
            .Where(z => z.KlasseId == DokumentKlasse.Teil && z.KlasseKey == teilId && z.Dokument.AktivKz).OrderBy(z => z.DokumentId)
            .Select(z => new DokumentZeile(z.DokumentId, z.Dokument.Bezeichnung, z.Dokument.Art.IstBild ? DokumentArt.Bild : DokumentArt.Pdf)).ToListAsync(ct);

        return new(teil, merkmale, bestaende, lieferanten, stuecklisten, dokumente);
    }

    /// <summary>Teile mit Bestand an einem Lagerort. Null, wenn es den Lagerort nicht gibt.</summary>
    public async Task<List<LagerortTeilZeile>?> AmLagerortAsync(int lagerortId, CancellationToken ct = default)
    {
        if (!await db.Lagerorte.AnyAsync(l => l.Id == lagerortId, ct))
            return null;

        return await db.Teile
            .Select(t => new { Teil = t, Familie = t.Familie.Bezeichnung,
                Menge = db.Buchungen.Where(b => b.LagerortId == lagerortId && b.TeilId == t.Id).Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge) })
            .Where(x => x.Menge != 0).OrderBy(x => x.Teil.Bezeichnung)
            .Select(x => new LagerortTeilZeile(x.Teil.Id, x.Teil.Bezeichnung, x.Teil.Beschreibung, x.Familie, x.Menge))
            .ToListAsync(ct);
    }

    private class TeilMitBestand
    {
        public required TeiTeil Teil { get; init; }
        public required decimal Bestand { get; init; }
    }

    private static readonly Expression<Func<TeilMitBestand, TeilZeile>> AlsZeile = x => new TeilZeile(
        x.Teil.Id, x.Teil.Bezeichnung, x.Teil.Beschreibung, x.Teil.FamilieId, x.Teil.Familie.Bezeichnung,
        x.Bestand, x.Teil.MinBestand, x.Teil.MaxBestand, x.Bestand < x.Teil.MinBestand, x.Teil.AktivKz,
        x.Teil.LetzteBuchungAm, x.Teil.LetzterLagerort!.Bezeichnung, x.Teil.LetzteBuchungsart);

    private IQueryable<TeilMitBestand> MitBestand(IQueryable<TeiTeil> teile) => teile.Select(t => new TeilMitBestand
    {
        Teil = t,
        Bestand = db.Buchungen.Where(b => b.TeilId == t.Id).Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge),
    });

    private IQueryable<TeilZeile> Zeilen(IQueryable<TeiTeil> teile) => MitBestand(teile).Select(AlsZeile);

    /// <summary>Leere Werte stehen am Ende. Bei gleichen Werten entscheidet die eindeutige Bezeichnung, damit beim Blättern nichts doppelt erscheint.</summary>
    private static IQueryable<TeilMitBestand> Sortieren(IQueryable<TeilMitBestand> teile, TeilSpalte spalte, bool absteigend)
    {
        return spalte switch
        {
            TeilSpalte.Beschreibung => Nach(teile.OrderBy(x => (x.Teil.Beschreibung ?? "") == ""), x => x.Teil.Beschreibung),
            TeilSpalte.Familie => Nach(null, x => x.Teil.Familie.Bezeichnung),
            TeilSpalte.Bestand => Nach(null, x => x.Bestand),
            TeilSpalte.MinBestand => Nach(null, x => x.Teil.MinBestand),
            TeilSpalte.MaxBestand => Nach(null, x => x.Teil.MaxBestand),
            TeilSpalte.Mangel => Nach(null, x => x.Bestand < x.Teil.MinBestand),
            TeilSpalte.LetzteBuchung => Nach(teile.OrderBy(x => x.Teil.LetzteBuchungAm == null), x => x.Teil.LetzteBuchungAm),
            TeilSpalte.LetzterLagerort => Nach(teile.OrderBy(x => x.Teil.LetzterLagerortId == null), x => x.Teil.LetzterLagerort!.Bezeichnung),
            _ => absteigend ? teile.OrderByDescending(x => x.Teil.Bezeichnung) : teile.OrderBy(x => x.Teil.Bezeichnung),
        };

        IQueryable<TeilMitBestand> Nach<TWert>(IOrderedQueryable<TeilMitBestand>? leereZuletzt, Expression<Func<TeilMitBestand, TWert>> wert) =>
            (leereZuletzt is null
                ? absteigend ? teile.OrderByDescending(wert) : teile.OrderBy(wert)
                : absteigend ? leereZuletzt.ThenByDescending(wert) : leereZuletzt.ThenBy(wert)).ThenBy(x => x.Teil.Bezeichnung);
    }

    /// <summary>Teiltextsuche, bei der %, _ und \ als normale Zeichen gelten.</summary>
    public static string Suchmuster(string text) =>
        "%" + text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
