using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Prüfpläne der Reparatur-Leistungen. Ein Prüfplan entsteht mit der ersten Änderung, angesprochen wird er über die Leistung.</summary>
public class PruefplanDienst(BvaDbContext db, LeistungDienst leistungen)
{
    public async Task<List<PruefplanDto>> AlleAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var plaene = await db.Pruefplaene.AsNoTracking()
            .Select(p => new { p.LeistungId, p.EingangspruefungKz, p.GeaendertAm, p.GeaendertVon, Schritte = p.Schritte.Count(s => s.AktivKz) })
            .ToDictionaryAsync(p => p.LeistungId, ct);
        return [.. (await leistungen.LeistungenAsync(auchInaktive, ct)).Where(l => l.Leistungsart == Leistungsart.Reparatur)
            .Select(l => plaene.GetValueOrDefault(l.Id) is { } p
                ? new PruefplanDto(l.Id, l.Bezeichnung, l.AktivKz, p.Schritte, p.EingangspruefungKz, p.GeaendertAm, p.GeaendertVon)
                : new PruefplanDto(l.Id, l.Bezeichnung, l.AktivKz, 0, false, null, null))];
    }

    /// <summary>Null, wenn es die Leistung nicht gibt oder sie keine Reparatur ist.</summary>
    public async Task<PruefplanDetail?> DetailAsync(int leistungId, CancellationToken ct = default)
    {
        if (!await IstReparaturAsync(leistungId, ct))
            return null;
        var planId = await db.Pruefplaene.Where(p => p.LeistungId == leistungId).Select(p => (int?)p.Id).SingleOrDefaultAsync(ct);
        if (planId is null)
            return new([], []);
        var schritte = await db.Pruefschritte.Where(s => s.PruefplanId == planId).OrderByDescending(s => s.AktivKz).ThenBy(s => s.Reihenfolge)
            .Select(s => new PruefschrittDto(s.Id, s.Bezeichnung, s.Art, s.Vorgabe, s.UntereGrenze, s.ObereGrenze, s.EinheitId,
                s.Einheit == null ? null : s.Einheit.Bezeichnung, s.AktivKz, new List<DokumentZeile>())).ToListAsync(ct);
        var ids = schritte.ConvertAll(s => s.Id);
        var dokumente = (await db.DokumentZuordnungen.Where(z => z.KlasseId == DokumentKlasse.Pruefschritt && ids.Contains(z.KlasseKey) && z.Dokument.AktivKz).OrderBy(z => z.DokumentId)
            .Select(z => new { z.KlasseKey, Zeile = new DokumentZeile(z.DokumentId, z.Dokument.Bezeichnung, z.Dokument.Art.IstBild ? DokumentArt.Bild : DokumentArt.Pdf) }).ToListAsync(ct))
            .ToLookup(z => z.KlasseKey, z => z.Zeile);
        return new(schritte.ConvertAll(s => s with { Dokumente = [.. dokumente[s.Id]] }), await db.DokumenteZu(DokumentKlasse.Pruefplan, planId.Value).ToListAsync(ct));
    }

    /// <summary>False, wenn es die Leistung nicht gibt oder sie keine Reparatur ist.</summary>
    public async Task<bool> KopfSpeichernAsync(int leistungId, PruefplanEingabe e, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        if (await PlanAsync(leistungId, e.Benutzer, ct) is not { } plan)
            return false;
        plan.EingangspruefungKz = e.EingangspruefungKz;
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return true;
    }

    /// <summary>Legt ohne Id am Ende an, sonst ändert es. Null, wenn es die Leistung oder den Schritt nicht gibt.</summary>
    public async Task<int?> SchrittSpeichernAsync(int leistungId, int? schrittId, PruefschrittEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        await GrenzenPruefenAsync(e, ct);
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        if (await PlanAsync(leistungId, e.Benutzer, ct) is not { } plan)
            return null;
        var schritt = schrittId is null ? null : await db.Pruefschritte.SingleOrDefaultAsync(s => s.Id == schrittId && s.PruefplanId == plan.Id, ct);
        if (schrittId is not null && schritt is null)
            return null;

        // Neue und wieder aktivierte Schritte kommen ans Ende.
        if (schritt is null || !schritt.AktivKz && e.AktivKz == true)
        {
            schritt ??= db.Add(new LblPruefschritt { PruefplanId = plan.Id, Bezeichnung = bezeichnung }).Entity;
            schritt.Reihenfolge = 1 + (await db.Pruefschritte.Where(s => s.PruefplanId == plan.Id).MaxAsync(s => (int?)s.Reihenfolge, ct) ?? 0);
        }
        (schritt.Bezeichnung, schritt.Art, schritt.AktivKz) = (bezeichnung, e.Art, e.AktivKz ?? schritt.AktivKz);
        schritt.Vorgabe = string.IsNullOrWhiteSpace(e.Vorgabe) ? null : e.Vorgabe.ReplaceLineEndings("\n").Trim();
        (schritt.UntereGrenze, schritt.ObereGrenze, schritt.EinheitId) = (e.UntereGrenze, e.ObereGrenze, e.EinheitId);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return schritt.Id;
    }

    private async Task GrenzenPruefenAsync(PruefschrittEingabe e, CancellationToken ct)
    {
        if (!Enum.IsDefined(e.Art))
            throw new RegelverletzungException("Bitte die Art des Prüfschritts wählen.");
        if (e.Art != Pruefart.Messend)
        {
            if (e.UntereGrenze is not null || e.ObereGrenze is not null || e.EinheitId is not null)
                throw new RegelverletzungException("Grenzen und Einheit gibt es nur bei messenden Prüfschritten.");
            return;
        }
        if (e.UntereGrenze is null && e.ObereGrenze is null)
            throw new RegelverletzungException("Bitte mindestens eine Grenze eingeben.");
        if (e.UntereGrenze > e.ObereGrenze)
            throw new RegelverletzungException("Die untere Grenze darf nicht größer als die obere sein.");
        if (!await db.Einheiten.AnyAsync(x => x.Id == e.EinheitId, ct))
            throw new RegelverletzungException("Bitte eine Einheit wählen.");
    }

    /// <summary>Tauscht mit dem nächsten aktiven Schritt, am Rand bleibt alles wie es ist. False, wenn es den aktiven Schritt nicht gibt.</summary>
    public async Task<bool> VerschiebenAsync(int leistungId, int schrittId, VerschiebenEingabe e, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        if (await PlanAsync(leistungId, e.Benutzer, ct) is not { } plan)
            return false;
        var schritte = await db.Pruefschritte.Where(s => s.PruefplanId == plan.Id && s.AktivKz).OrderBy(s => s.Reihenfolge).ToListAsync(ct);
        var stelle = schritte.FindIndex(s => s.Id == schrittId);
        if (stelle < 0)
            return false;
        var ziel = stelle + (e.NachOben ? -1 : 1);
        if (ziel < 0 || ziel >= schritte.Count)
            return true;
        (schritte[stelle].Reihenfolge, schritte[ziel].Reihenfolge) = (schritte[ziel].Reihenfolge, schritte[stelle].Reihenfolge);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return true;
    }

    /// <summary>Id des Schritts oder ohne Schritt die des Prüfplans, als Ziel für Dokumente. Null, wenn es ihn noch nicht gibt.</summary>
    internal Task<int?> DokumentZielAsync(int leistungId, int? schrittId, CancellationToken ct) => schrittId is null
        ? db.Pruefplaene.Where(p => p.LeistungId == leistungId).Select(p => (int?)p.Id).SingleOrDefaultAsync(ct)
        : db.Pruefschritte.Where(s => s.Id == schrittId && s.Pruefplan.LeistungId == leistungId).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct);

    /// <summary>Vermerkt am Prüfplan, dass sich ein Dokument an ihm oder einem seiner Schritte ändert. Andere Dokumente bleiben unberührt. Braucht eine Transaktion.</summary>
    internal async Task DokumentGeaendertAsync(int dokumentId, string? benutzer, CancellationToken ct)
    {
        var leistungId = await db.DokumentZuordnungen.Where(z => z.DokumentId == dokumentId && z.Dokument.AktivKz)
            .Select(z => z.KlasseId == DokumentKlasse.Pruefplan ? db.Pruefplaene.Where(p => p.Id == z.KlasseKey).Select(p => (int?)p.LeistungId).FirstOrDefault()
                : z.KlasseId == DokumentKlasse.Pruefschritt ? db.Pruefschritte.Where(s => s.Id == z.KlasseKey).Select(s => (int?)s.Pruefplan.LeistungId).FirstOrDefault() : null)
            .FirstOrDefaultAsync(l => l != null, ct);
        if (leistungId is not { } id)
            return;
        await PlanAsync(id, benutzer, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> IstReparaturAsync(int leistungId, CancellationToken ct) =>
        await db.Leistungen.Where(l => l.Id == leistungId).Select(l => (int?)l.KategorieId).SingleOrDefaultAsync(ct) is { } kategorie
        && await leistungen.ArtAsync(kategorie, ct) == Leistungsart.Reparatur;

    /// <summary>
    /// Sperrt den Prüfplan bis zum Ende der Transaktion, legt ihn bei Bedarf an und vermerkt die Änderung.
    /// So entsteht auch bei gleichzeitigem Speichern nur einer. Null wie bei KopfSpeichernAsync.
    /// </summary>
    private async Task<LblPruefplan?> PlanAsync(int leistungId, string? benutzer, CancellationToken ct)
    {
        benutzer = Pflichtfeld.Pruefen(benutzer, "Benutzer");
        if (!await IstReparaturAsync(leistungId, ct))
            return null;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "lblPruefplan" ("LeistungId", "EingangspruefungKz", "GeaendertAm", "GeaendertVon")
            VALUES ({leistungId}, false, now(), {benutzer}) ON CONFLICT ("LeistungId") DO NOTHING
            """, ct);
        var plan = (await db.Pruefplaene.FromSql($"""SELECT * FROM "lblPruefplan" WHERE "LeistungId" = {leistungId} FOR UPDATE""").ToListAsync(ct)).Single();
        (plan.GeaendertAm, plan.GeaendertVon) = (DateTime.UtcNow, benutzer);
        return plan;
    }
}
