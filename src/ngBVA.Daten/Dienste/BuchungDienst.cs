using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class BuchungDienst(BvaDbContext db)
{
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
        await db.LagerorteSperrenAsync([vonLagerortId, nachLagerortId], ct);

        // Getrennt gespeichert, damit der Trigger den Zugang zuletzt sieht und das Ziel der letzte Lagerort ist.
        var zeitpunkt = DateTime.UtcNow;
        db.Buchungen.Add(Neu(teilId, vonLagerortId, Buchungsart.Abgang, menge, benutzer, bemerkung, zeitpunkt));
        await db.SaveChangesAsync(ct);
        db.Buchungen.Add(Neu(teilId, nachLagerortId, Buchungsart.Zugang, menge, benutzer, bemerkung, zeitpunkt));
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
    }

    public async Task<BuchungenSeite> SuchenAsync(BuchungSuche suche, CancellationToken ct = default)
    {
        IQueryable<TeiBuchung> buchungen = db.Buchungen;
        if (!string.IsNullOrWhiteSpace(suche.Text))
        {
            var muster = TeileDienst.Suchmuster(suche.Text);
            buchungen = buchungen.Where(b => EF.Functions.ILike(b.Teil.Bezeichnung, muster, "\\")
                || EF.Functions.ILike(b.Lagerort.Bezeichnung, muster, "\\") || EF.Functions.ILike(b.Bemerkung!, muster, "\\"));
        }
        if (suche.TeilId is { } teilId)
            buchungen = buchungen.Where(b => b.TeilId == teilId);
        if (suche.Buchungsart is { } art)
            buchungen = buchungen.Where(b => b.Buchungsart == art);
        if (suche.Von?.UtcDateTime is { } von)
            buchungen = buchungen.Where(b => b.Zeitpunkt >= von);
        if (suche.Bis?.UtcDateTime is { } bis)
            buchungen = buchungen.Where(b => b.Zeitpunkt < bis);

        var groesse = Math.Clamp(suche.SeitenGroesse, 1, 500);
        var gesamt = await buchungen.CountAsync(ct);
        var zeilen = await Sortieren(buchungen, suche.Sortierung, suche.Absteigend)
            .Skip((Math.Max(suche.Seite, 1) - 1) * groesse).Take(groesse).Select(AlsDto).ToListAsync(ct);
        return new(gesamt, zeilen);
    }

    public static readonly Expression<Func<TeiBuchung, BuchungDto>> AlsDto = b => new BuchungDto(b.Id, b.TeilId, b.Teil.Bezeichnung,
        b.LagerortId, b.Lagerort.Bezeichnung, b.Buchungsart, b.Menge, b.Zeitpunkt, b.Benutzer, b.Bemerkung);

    /// <summary>Leere Bemerkungen stehen am Ende. Bei gleichen Werten kommt die neueste Buchung zuerst, die Id macht die Reihenfolge beim Blättern eindeutig.</summary>
    private static IQueryable<TeiBuchung> Sortieren(IQueryable<TeiBuchung> buchungen, BuchungSpalte spalte, bool absteigend)
    {
        return spalte switch
        {
            BuchungSpalte.Teil => Nach(b => b.Teil.Bezeichnung),
            BuchungSpalte.Lagerort => Nach(b => b.Lagerort.Bezeichnung),
            BuchungSpalte.Buchungsart => Nach(b => b.Buchungsart),
            BuchungSpalte.Menge => Nach(b => b.Menge),
            BuchungSpalte.Benutzer => Nach(b => b.Benutzer),
            BuchungSpalte.Bemerkung => NeuesteZuerst(absteigend
                ? buchungen.OrderBy(b => (b.Bemerkung ?? "") == "").ThenByDescending(b => b.Bemerkung)
                : buchungen.OrderBy(b => (b.Bemerkung ?? "") == "").ThenBy(b => b.Bemerkung)),
            _ => absteigend
                ? buchungen.OrderByDescending(b => b.Zeitpunkt).ThenByDescending(b => b.Id)
                : buchungen.OrderBy(b => b.Zeitpunkt).ThenBy(b => b.Id),
        };

        IQueryable<TeiBuchung> Nach<TWert>(Expression<Func<TeiBuchung, TWert>> wert) =>
            NeuesteZuerst(absteigend ? buchungen.OrderByDescending(wert) : buchungen.OrderBy(wert));

        static IQueryable<TeiBuchung> NeuesteZuerst(IOrderedQueryable<TeiBuchung> sortiert) =>
            sortiert.ThenByDescending(b => b.Zeitpunkt).ThenByDescending(b => b.Id);
    }

    private async Task BestandPruefenAsync(int teilId, int lagerortId, decimal menge, CancellationToken ct)
    {
        await db.TeileSperrenAsync([teilId], ct);
        var bestand = (await db.BestandJeLagerortAsync(teilId, ct)).Find(b => b.LagerortId == lagerortId)?.Menge ?? 0;
        if (bestand < menge)
            throw new RegelverletzungException($"Der Bestand am Lagerort reicht nicht aus: {bestand} vorhanden, {menge} angefordert.");
    }

    private async Task PruefenAsync(int teilId, int[] lagerortIds, decimal menge, CancellationToken ct)
    {
        if (menge <= 0)
            throw new RegelverletzungException("Die Menge muss größer als 0 sein.");
        if (!await db.Teile.Aktive().AnyAsync(t => t.Id == teilId, ct))
            throw new RegelverletzungException($"Teil {teilId} ist nicht vorhanden oder inaktiv.");
        if (await db.Lagerorte.Aktive().CountAsync(l => lagerortIds.Contains(l.Id), ct) != lagerortIds.Length)
            throw new RegelverletzungException("Der Lagerort ist nicht vorhanden oder inaktiv.");
    }

    internal static TeiBuchung Neu(int teilId, int lagerortId, Buchungsart art, decimal menge, string benutzer,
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
