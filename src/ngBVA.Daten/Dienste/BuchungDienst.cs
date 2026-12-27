using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class BuchungDienst(BvaDbContext db)
{
    /// <summary>Löscht eine Buchung, sofern der Bestand dadurch nicht negativ wird. False, wenn es sie nicht gibt.</summary>
    public async Task<bool> LoeschenAsync(int buchungId, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        var teilId = await db.Buchungen.Where(b => b.Id == buchungId).Select(b => (int?)b.TeilId).SingleOrDefaultAsync(ct);
        if (teilId is null)
            return false;

        // Erst nach der Sperre laden, damit zwei gleichzeitige Löschungen sich nicht überholen.
        await SperrenAsync(teilId.Value, ct);
        var buchung = await db.Buchungen.SingleOrDefaultAsync(b => b.Id == buchungId, ct);
        if (buchung is null)
            return false;

        await PruefenAsync(buchung.TeilId, [buchung.LagerortId], buchung.Menge, ct);
        if (buchung.Buchungsart == Buchungsart.Zugang)
            await BestandPruefenAsync(buchung.TeilId, buchung.LagerortId, buchung.Menge, ct);

        db.Buchungen.Remove(buchung);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return true;
    }

    /// <summary>Liefert die Id der neuen Buchung.</summary>
    public async Task<int> BuchenAsync(int teilId, int lagerortId, Buchungsart art, decimal menge, string benutzer,
        string? bemerkung = null, CancellationToken ct = default)
    {
        Pflichtfeld.Pruefen(benutzer, "Benutzer");
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await PruefenAsync(teilId, [lagerortId], menge, ct);
        if (art == Buchungsart.Abgang)
            await BestandPruefenAsync(teilId, lagerortId, menge, ct);
        var buchung = Neu(teilId, lagerortId, art, menge, benutzer, bemerkung, DateTime.UtcNow);
        db.Buchungen.Add(buchung);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return buchung.Id;
    }

    /// <summary>Bucht Abgang und Zugang gemeinsam, also entweder beide oder keine.</summary>
    public async Task UmbuchenAsync(int teilId, int vonLagerortId, int nachLagerortId, decimal menge, string benutzer,
        string? bemerkung = null, CancellationToken ct = default)
    {
        Pflichtfeld.Pruefen(benutzer, "Benutzer");
        if (vonLagerortId == nachLagerortId)
            throw new RegelverletzungException("Eine Umbuchung braucht zwei verschiedene Lagerorte.");
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await PruefenAsync(teilId, [vonLagerortId, nachLagerortId], menge, ct);
        await BestandPruefenAsync(teilId, vonLagerortId, menge, ct);

        var zeitpunkt = DateTime.UtcNow;
        db.Buchungen.AddRange(
            Neu(teilId, vonLagerortId, Buchungsart.Abgang, menge, benutzer, bemerkung, zeitpunkt),
            Neu(teilId, nachLagerortId, Buchungsart.Zugang, menge, benutzer, bemerkung, zeitpunkt));
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
    }

    private async Task BestandPruefenAsync(int teilId, int lagerortId, decimal menge, CancellationToken ct)
    {
        await SperrenAsync(teilId, ct);
        var bestand = (await db.BestandJeLagerortAsync(teilId, ct)).Find(b => b.LagerortId == lagerortId)?.Menge ?? 0;
        if (bestand < menge)
            throw new RegelverletzungException($"Der Bestand am Lagerort reicht nicht aus: {bestand} vorhanden, {menge} angefordert.");
    }

    /// <summary>Sperrt das Teil bis zum Ende der Transaktion, damit gleichzeitige Abgänge nacheinander prüfen.</summary>
    private Task SperrenAsync(int teilId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "teiTeil" WHERE "Id" = {teilId} FOR UPDATE""", ct);

    private async Task PruefenAsync(int teilId, int[] lagerortIds, decimal menge, CancellationToken ct)
    {
        if (menge <= 0)
            throw new RegelverletzungException("Die Menge muss größer als 0 sein.");
        if (!await db.Teile.Aktive().AnyAsync(t => t.Id == teilId, ct))
            throw new RegelverletzungException($"Teil {teilId} ist nicht vorhanden oder inaktiv.");
        if (await db.Lagerorte.Aktive().CountAsync(l => lagerortIds.Contains(l.Id), ct) != lagerortIds.Length)
            throw new RegelverletzungException("Der Lagerort ist nicht vorhanden oder inaktiv.");
    }

    private static TeiBuchung Neu(int teilId, int lagerortId, Buchungsart art, decimal menge, string benutzer,
        string? bemerkung, DateTime zeitpunkt) => new()
    {
        TeilId = teilId,
        LagerortId = lagerortId,
        Buchungsart = art,
        Menge = menge,
        Benutzer = benutzer,
        Bemerkung = bemerkung,
        Zeitpunkt = zeitpunkt,
    };
}
