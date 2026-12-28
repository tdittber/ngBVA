using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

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
            .Select(m => new TeilMerkmalZeile(m.MerkmalId, m.Merkmal.Bezeichnung, m.Einheit!.Bezeichnung, m.EinheitId, m.WertZahl, m.WertText, m.MerkmalWertId, m.MerkmalWert!.Wert))
            .ToListAsync(ct);

        var mengen = (await db.BestandJeLagerortAsync(teilId, ct)).Where(b => b.Menge != 0).ToDictionary(b => b.LagerortId, b => b.Menge);
        var bestaende = (await db.Lagerorte.Where(l => mengen.Keys.Contains(l.Id)).OrderBy(l => l.Bezeichnung).ToListAsync(ct))
            .Select(l => new TeilBestandZeile(l.Id, l.Bezeichnung, mengen[l.Id])).ToList();

        var lieferanten = await db.LieferantTeile.Where(l => l.TeilId == teilId && l.Lieferant.AktivKz)
            .OrderBy(l => l.Einzelpreis)
            .Select(l => new TeilLieferantZeile(l.Id, l.LieferantId, l.Lieferant.Name, l.Artikelnummer, l.Einzelpreis))
            .ToListAsync(ct);

        var stuecklisten = await db.StuecklistePositionen.Where(p => p.TeilId == teilId && p.Stueckliste.AktivKz)
            .OrderBy(p => p.Stueckliste.Bezeichnung).ThenBy(p => p.Position)
            .Select(p => new TeilStuecklisteZeile(p.Id, p.StuecklisteId, p.Stueckliste.Bezeichnung, p.Menge, p.Position))
            .ToListAsync(ct);

        var dokumente = await db.DokumentZuordnungen
            .Where(z => z.KlasseId == DokumentKlasse.Teil && z.KlasseKey == teilId && z.Dokument.AktivKz).OrderBy(z => z.DokumentId)
            .Select(z => new DokumentZeile(z.DokumentId, z.Dokument.Bezeichnung, z.Dokument.Art.IstBild ? DokumentArt.Bild : DokumentArt.Pdf)).ToListAsync(ct);

        return new(teil, merkmale, bestaende, lieferanten, stuecklisten, dokumente);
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
