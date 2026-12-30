using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class MerkmalDienst(BvaDbContext db)
{
    /// <summary>
    /// Aktive Merkmale der Familie einschließlich der von übergeordneten Familien geerbten. Eigene zuerst, dann die der
    /// nächstgelegenen Familie. Ein eigenes Merkmal, das auch geerbt wird, gilt als geerbt.
    /// </summary>
    public async Task<List<TeiMerkmal>> MerkmaleDerFamilieAsync(int familieId, CancellationToken ct = default, bool nurEigene = false)
    {
        // Es gibt nur wenige Familien, deshalb wird die Hierarchie im Speicher aufgelöst.
        var parents = await db.Familien.ToDictionaryAsync(f => f.Id, f => f.ParentId, ct);
        // Die Familie selbst und ihre übergeordneten, von unten nach oben. Bei einem Zyklus endet die Schleife.
        var linie = new List<int>();
        for (int? id = familieId; id is { } aktuell && !linie.Contains(aktuell);)
        {
            linie.Add(aktuell);
            id = nurEigene ? null : parents.GetValueOrDefault(aktuell);
        }

        var zuordnungen = await db.FamilieMerkmale.Include(fm => fm.Merkmal)
            .Where(fm => fm.Merkmal.AktivKz && linie.Contains(fm.FamilieId)).ToListAsync(ct);
        return [.. zuordnungen.GroupBy(fm => fm.MerkmalId).Select(g => g.MaxBy(fm => linie.IndexOf(fm.FamilieId))!)
            .OrderBy(fm => linie.IndexOf(fm.FamilieId)).ThenBy(fm => fm.Reihenfolge).ThenBy(fm => fm.Merkmal.Bezeichnung)
            .Select(fm => fm.Merkmal)];
    }

    /// <summary>Hängt ein Merkmal an die eigenen Merkmale der Familie an. Ist es schon zugeordnet, bleibt es an seiner Stelle.</summary>
    public async Task ZuordnenAsync(int familieId, int merkmalId, CancellationToken ct = default)
    {
        if (await db.FamilieMerkmale.AnyAsync(fm => fm.FamilieId == familieId && fm.MerkmalId == merkmalId, ct))
            return;
        var letzte = await db.FamilieMerkmale.Where(fm => fm.FamilieId == familieId).MaxAsync(fm => (int?)fm.Reihenfolge, ct) ?? 0;
        db.Add(new TeiFamilieMerkmal { FamilieId = familieId, MerkmalId = merkmalId, Reihenfolge = letzte + 1 });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Ersetzt die eigenen Merkmale der Familie in der angegebenen Reihenfolge. Inaktive Merkmale bleiben zugeordnet und kommen ans Ende.</summary>
    public async Task ZuordnungenSetzenAsync(int familieId, int[] merkmalIds, CancellationToken ct = default)
    {
        if (!await db.Familien.AnyAsync(f => f.Id == familieId, ct))
            throw new RegelverletzungException($"Familie {familieId} ist nicht vorhanden.");

        var vorhanden = await db.FamilieMerkmale.Include(fm => fm.Merkmal).Where(fm => fm.FamilieId == familieId).ToListAsync(ct);
        var inaktive = vorhanden.Where(fm => !fm.Merkmal.AktivKz).OrderBy(fm => fm.Reihenfolge).Select(fm => fm.MerkmalId);
        var ids = merkmalIds.Union(inaktive).ToList();
        db.RemoveRange(vorhanden.Where(fm => !ids.Contains(fm.MerkmalId)));
        foreach (var (stelle, id) in ids.Index())
        {
            var zuordnung = vorhanden.Find(fm => fm.MerkmalId == id);
            if (zuordnung is null)
                db.Add(zuordnung = new() { FamilieId = familieId, MerkmalId = id });
            zuordnung.Reihenfolge = stelle + 1;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Katalogwerte ohne jene, die nur noch inaktiven Teilen zugeordnet sind.</summary>
    public Task<List<TeiMerkmalWert>> SichtbareWerteAsync(int katalogId, CancellationToken ct = default) =>
        db.MerkmalWerte
            .Where(w => w.KatalogId == katalogId)
            .Where(w => !w.TeilMerkmale.Any() || w.TeilMerkmale.Any(tm => tm.Teil.AktivKz))
            .OrderBy(w => w.Wert)
            .ToListAsync(ct);

    public async Task WertSetzenAsync(int teilId, int merkmalId, decimal? zahl = null, string? text = null,
        int? merkmalWertId = null, int? einheitId = null, CancellationToken ct = default)
    {
        var teil = await db.Teile.FindAsync([teilId], ct)
            ?? throw new RegelverletzungException($"Teil {teilId} ist nicht vorhanden.");
        var merkmal = (await MerkmaleDerFamilieAsync(teil.FamilieId, ct)).Find(m => m.Id == merkmalId)
            ?? throw new RegelverletzungException($"Merkmal {merkmalId} gehört nicht zur Familie des Teils.");

        if (merkmal.Typ == MerkmalTyp.Attributiv)
        {
            if (zahl is not null || text is not null || einheitId is not null || merkmalWertId is null
                || !await db.MerkmalWerte.AnyAsync(w => w.Id == merkmalWertId && w.KatalogId == merkmal.KatalogId, ct))
                throw new RegelverletzungException($"'{merkmal.Bezeichnung}' braucht einen Wert aus seinem Katalog.");
        }
        else if (merkmal.EinheitKatalogId is { } einheitKatalogId)
        {
            if (zahl is null || text is not null || merkmalWertId is not null
                || !await db.Einheiten.AnyAsync(e => e.Id == einheitId && e.KatalogId == einheitKatalogId, ct))
                throw new RegelverletzungException($"'{merkmal.Bezeichnung}' braucht eine Zahl und eine Einheit aus seinem Einheiten-Katalog.");
        }
        else if (merkmalWertId is not null || einheitId is not null || zahl is null == text is null)
        {
            throw new RegelverletzungException($"'{merkmal.Bezeichnung}' braucht genau eine Zahl oder einen Text.");
        }

        var eintrag = await db.TeilMerkmale.FindAsync([teilId, merkmalId], ct);
        if (eintrag is null)
            db.TeilMerkmale.Add(eintrag = new TeiTeilMerkmal { TeilId = teilId, MerkmalId = merkmalId });
        (eintrag.WertZahl, eintrag.WertText, eintrag.MerkmalWertId, eintrag.EinheitId) = (zahl, text, merkmalWertId, einheitId);
        await db.SaveChangesAsync(ct);
    }
}
