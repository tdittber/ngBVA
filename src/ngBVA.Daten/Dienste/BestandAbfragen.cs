using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public record Lagerbestand(int LagerortId, decimal Menge);

public static class BestandAbfragen
{
    public static Task<decimal> GesamtbestandAsync(this BvaDbContext db, int teilId, CancellationToken ct = default) =>
        db.Buchungen.Where(b => b.TeilId == teilId)
            .SumAsync(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge, ct);

    public static Task<List<Lagerbestand>> BestandJeLagerortAsync(this BvaDbContext db, int teilId, CancellationToken ct = default) =>
        db.Buchungen.Where(b => b.TeilId == teilId)
            .GroupBy(b => b.LagerortId)
            .Select(g => new Lagerbestand(g.Key, g.Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge)))
            .ToListAsync(ct);

    public static IQueryable<T> Aktive<T>(this IQueryable<T> abfrage) where T : class, IStammdatum =>
        abfrage.Where(x => x.AktivKz);
}
