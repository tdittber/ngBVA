using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Nummer des ersten Auftrags. Danach wird fortlaufend gezählt, eine höhere Angabe wirkt auch später noch.</summary>
public record AuftragEinstellungen(int ErsteNummer);

public class AuftragDienst(BvaDbContext db, StuecklisteDienst stuecklisten, LebenslaufDienst lebenslaeufe, AuftragEinstellungen einstellungen)
{
    public async Task<List<AuftragDto>> AlleAsync(CancellationToken ct = default)
    {
        var auftraege = await db.Auftraege.AsNoTracking().OrderBy(a => a.Nummer)
            .Select(a => new { Auftrag = a, Positionen = a.Positionen.Count, Erledigt = a.Positionen.Count(p => p.ErledigtKz) }).ToListAsync(ct);
        var kunden = new Baum<AufKunde>(await db.Kunden.AsNoTracking().ToListAsync(ct));
        return auftraege.ConvertAll(x => new AuftragDto(x.Auftrag.Id, x.Auftrag.Nummer, x.Auftrag.KundeId, KundeDienst.Anzeigename(kunden, x.Auftrag.KundeId), x.Auftrag.Status,
            x.Auftrag.StatusSeit, x.Auftrag.KundenAuftragNr, x.Auftrag.Anlagedatum, x.Auftrag.Auftragseingang, x.Auftrag.Bemerkung, x.Positionen, x.Erledigt));
    }

    /// <summary>Null, wenn es den Auftrag nicht gibt.</summary>
    public async Task<AuftragDetail?> DetailAsync(int id, CancellationToken ct = default)
    {
        if (!await db.Auftraege.AnyAsync(a => a.Id == id, ct))
            return null;
        var positionen = await db.AuftragPositionen.Where(p => p.AuftragId == id).OrderBy(p => p.Reihenfolge)
            .Select(p => new AuftragPosDto(p.Id, p.LeistungId, p.Leistung.Bezeichnung, p.Menge, p.Preis, p.KundenPosition, p.ErledigtKz,
                db.Vorgaenge.Count(v => v.AuftragPosId == p.Id && v.Vorgangsart == Vorgangsart.Eingang))).ToListAsync(ct);
        return new(positionen, await db.DokumenteZu(DokumentKlasse.Auftrag, id).ToListAsync(ct), await db.Komponenten.CountAsync(k => k.AuftragPos!.AuftragId == id, ct));
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es den Auftrag nicht gibt.</summary>
    public async Task<int?> SpeichernAsync(int? id, AuftragEingabe e, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(e.Status))
            throw new RegelverletzungException("Der Status ist nicht bekannt.");
        if (!await db.Kunden.AnyAsync(k => k.Id == e.KundeId, ct))
            throw new RegelverletzungException("Bitte einen Kunden wählen.");

        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        AufAuftrag? auftrag;
        if (id is null)
        {
            // Nacheinander, damit keine Nummer doppelt vergeben wird.
            await db.Database.ExecuteSqlAsync($"""LOCK TABLE "aufAuftrag" IN SHARE ROW EXCLUSIVE MODE""", ct);
            var letzte = await db.Auftraege.MaxAsync(a => (int?)a.Nummer, ct) ?? 0;
            auftrag = db.Add(new AufAuftrag { Nummer = Math.Max(letzte + 1, einstellungen.ErsteNummer), Anlagedatum = Zeit.Tag(DateTime.UtcNow) }).Entity;
        }
        else
            auftrag = await db.Auftraege.FindAsync([id], ct);
        if (auftrag is null)
            return null;
        if (id is not null && auftrag.KundeId != e.KundeId && await db.Vorgaenge.AnyAsync(v => v.AuftragPos!.AuftragId == id, ct))
            throw new RegelverletzungException("Der Kunde kann nach einem Eingang nicht mehr geändert werden, weil er in der Kennung der Komponenten steht.");
        var status = e.AngezeigterStatus == e.Status ? auftrag.Status : e.Status;
        if (id is { } vorhanden && auftrag.Status != status)
            await lebenslaeufe.StatuswechselAsync(vorhanden, status, e.Benutzer, ct);
        if (auftrag.Status != status)
            (auftrag.Status, auftrag.StatusSeit) = (status, DateTime.UtcNow);
        (auftrag.KundeId, auftrag.KundenAuftragNr, auftrag.Auftragseingang, auftrag.Bemerkung) = (e.KundeId, Text(e.KundenAuftragNr), e.Auftragseingang, Text(e.Bemerkung));
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return auftrag.Id;
    }

    /// <summary>Legt eine Position an oder ändert sie. Null, wenn es sie in diesem Auftrag nicht gibt.</summary>
    public async Task<int?> PositionSpeichernAsync(int auftragId, int? posId, AuftragPosEingabe e, CancellationToken ct = default)
    {
        if (e.Menge is <= 0 or > AuftragRegeln.MaxMenge || decimal.Round(e.Menge, 3) != e.Menge)
            throw new RegelverletzungException("Die Menge muss größer als 0 sein, mit höchstens drei Nachkommastellen.");
        if (await db.Leistungen.Where(l => l.Id == e.LeistungId).Select(l => (decimal?)l.Preis).SingleOrDefaultAsync(ct) is not { } listenpreis)
            throw new RegelverletzungException("Bitte eine Leistung wählen.");
        var preis = e.Preis ?? listenpreis;
        LeistungDienst.PreisPruefen(preis);
        if (!await AenderbarAsync(auftragId, ct))
            return null;

        var pos = posId is null
            ? db.Add(new AufAuftragPos { AuftragId = auftragId, Reihenfolge = 1 + (await db.AuftragPositionen.Where(p => p.AuftragId == auftragId).MaxAsync(p => (int?)p.Reihenfolge, ct) ?? 0) }).Entity
            : await db.AuftragPositionen.SingleOrDefaultAsync(p => p.AuftragId == auftragId && p.Id == posId, ct);
        if (pos is null)
            return null;
        if (posId is not null && pos.LeistungId != e.LeistungId)
            await OhneEingangAsync(pos.Id, "Ihre Leistung kann nicht mehr geändert werden", ct);
        (pos.LeistungId, pos.Menge, pos.Preis, pos.KundenPosition, pos.ErledigtKz) = (e.LeistungId, e.Menge, preis, Text(e.KundenPosition), e.ErledigtKz);
        await db.SaveChangesAsync(ct);
        return pos.Id;
    }

    /// <summary>False, wenn es die Position in diesem Auftrag nicht gibt.</summary>
    public async Task<bool> PositionEntfernenAsync(int auftragId, int posId, CancellationToken ct = default)
    {
        if (!await AenderbarAsync(auftragId, ct))
            return false;
        await OhneEingangAsync(posId, "Sie kann nicht mehr entfernt werden", ct);
        return await db.AuftragPositionen.Where(p => p.AuftragId == auftragId && p.Id == posId).ExecuteDeleteAsync(ct) > 0;
    }

    private async Task OhneEingangAsync(int posId, string folge, CancellationToken ct)
    {
        if (await db.Vorgaenge.AnyAsync(v => v.AuftragPosId == posId, ct))
            throw new RegelverletzungException($"Zu dieser Position gibt es schon einen Eingang. {folge}.");
    }

    /// <summary>Vergleicht den Bedarf der noch nicht erledigten Positionen mit dem Bestand. Null, wenn es den Auftrag nicht gibt.</summary>
    public async Task<AuftragBedarf?> BedarfAsync(int id, CancellationToken ct = default)
    {
        if (!await db.Auftraege.AnyAsync(a => a.Id == id, ct))
            return null;
        var offene = await db.AuftragPositionen.Where(p => p.AuftragId == id && !p.ErledigtKz).OrderBy(p => p.Reihenfolge)
            .Select(p => new
            {
                p.Menge,
                p.Leistung.Bezeichnung,
                Teile = p.Leistung.Stueckliste!.Positionen.Where(s => s.Variante == null).Select(s => new { s.TeilId, Teil = s.Teil.Bezeichnung, s.Menge }).ToList(),
            }).ToListAsync(ct);
        var bedarf = offene.SelectMany(p => p.Teile.Select(t => (t.TeilId, t.Teil, Menge: t.Menge * p.Menge)))
            .GroupBy(t => (t.TeilId, t.Teil)).Select(g => (g.Key.TeilId, g.Key.Teil, g.Sum(t => t.Menge)))
            .OrderBy(t => t.Teil, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new(await stuecklisten.GegenBestandAsync(bedarf, ct), [.. offene.Where(p => p.Teile.Count == 0).Select(p => p.Bezeichnung).Distinct()]);
    }

    private async Task<bool> AenderbarAsync(int auftragId, CancellationToken ct)
    {
        var status = await db.Auftraege.Where(a => a.Id == auftragId).Select(a => (AuftragStatus?)a.Status).SingleOrDefaultAsync(ct);
        if (status is { } s && AuftragRegeln.Gruppe(s) == AuftragGruppe.Abgeschlossen)
            throw new RegelverletzungException("Der Auftrag ist abgeschlossen. Zum Ändern der Positionen bitte zuerst den Status zurücksetzen.");
        return status is not null;
    }

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();
}
