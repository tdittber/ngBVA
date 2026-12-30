using Microsoft.EntityFrameworkCore;

namespace ngBVA.Daten.Dienste;

/// <summary>
/// Sperren bis zum Ende der Transaktion. Damit sich gleichzeitige Buchungen nicht gegenseitig blockieren,
/// immer erst die Teile und dann die Lagerorte sperren, jeweils alle auf einmal.
/// </summary>
public static class Sperren
{
    /// <summary>Gleichzeitige Abgänge desselben Teils prüfen dadurch nacheinander den Bestand.</summary>
    public static Task TeileSperrenAsync(this BvaDbContext db, int[] ids, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "teiTeil" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR UPDATE""", ct);

    /// <summary>Der Trigger auf teiBuchung ändert die Lagerorte. NO KEY, damit die Fremdschlüsselprüfung anderer Buchungen nicht wartet.</summary>
    public static Task LagerorteSperrenAsync(this BvaDbContext db, int[] ids, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "teiLagerort" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR NO KEY UPDATE""", ct);
}
