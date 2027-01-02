using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class KundeDienst(BvaDbContext db)
{
    public async Task<List<KundeDto>> AlleAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var baum = new Baum<AufKunde>(await db.Kunden.AsNoTracking().OrderBy(k => k.Name).ToListAsync(ct));
        return [.. baum.Alle.Where(k => auchInaktive || k.AktivKz)
            .Select(k => new KundeDto(k.Id, k.Name, Anzeigename(baum, k.Id), k.ParentId, Eigene(k), Wirksam(baum, k.Id), k.AktivKz))];
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es den Kunden nicht gibt.</summary>
    public async Task<int?> SpeichernAsync(int? id, KundeEingabe e, CancellationToken ct = default)
    {
        var (name, a) = (Pflichtfeld.Pruefen(e.Name, "Name"), e.Angaben ?? new());
        var kuerzel = Kuerzel.Pruefen(a.Kuerzel);
        if (a.Rechnungsverfahren is { } verfahren && !Enum.IsDefined(verfahren))
            throw new RegelverletzungException("Das Rechnungsverfahren ist nicht bekannt.");
        if (e.ParentId is null && (kuerzel is null || a.Rechnungsverfahren is null))
            throw new RegelverletzungException("Kürzel und Rechnungsverfahren sind bei einem Kunden ohne übergeordneten Kunden Pflicht.");

        // Nacheinander, sonst könnten zwei gleichzeitige Änderungen den Baum zu einem Kreis schließen.
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""LOCK TABLE "aufKunde" IN SHARE ROW EXCLUSIVE MODE""", ct);
        var alle = await db.Kunden.ToListAsync(ct);
        if (e.ParentId is { } parent)
        {
            var vorhandene = new Baum<AufKunde>(alle);
            vorhandene.EinordnungPruefen(id, parent);
            name = OhneNamenVonOben(name, Anzeigename(vorhandene, parent));
        }
        var kunde = id is null ? db.Add(new AufKunde { Name = name }).Entity : alle.Find(k => k.Id == id);
        if (kunde is null)
            return null;
        (kunde.Name, kunde.ParentId, kunde.AktivKz) = (name, e.ParentId, e.AktivKz ?? kunde.AktivKz);
        (kunde.Kuerzel, kunde.Rechnungsverfahren, kunde.RechnungEmail) = (kuerzel, a.Rechnungsverfahren, Text(a.RechnungEmail));
        (kunde.Ansprechpartner, kunde.Rechnungsanschrift, kunde.Lieferanschrift) = (Text(a.Ansprechpartner), Text(a.Rechnungsanschrift), Text(a.Lieferanschrift));
        (kunde.UstId, kunde.LieferantenNr, kunde.Anmerkung) = (Text(a.UstId), Text(a.LieferantenNr), Text(a.Anmerkung));
        await db.SaveChangesAsync(ct);

        // Auch die Standorte, denn sie übernehmen Angaben von hier.
        var baum = new Baum<AufKunde>(id is null ? [.. alle, kunde] : alle);
        foreach (var betroffen in baum.MitUntergeordneten(kunde.Id))
            if (Wirksam(baum, betroffen) is { Rechnungsverfahren: Rechnungsverfahren.Email, RechnungEmail: null })
                throw new RegelverletzungException($"Für Rechnungen per E-Mail fehlt die E-Mail-Adresse{(betroffen == kunde.Id ? null : $" beim Kunden {Anzeigename(baum, betroffen)}")}.");
        await transaktion.CommitAsync(ct);
        return kunde.Id;
    }

    /// <summary>Der ganze Name mit denen der übergeordneten Kunden davor, z.B. JCI Dresden.</summary>
    internal static string Anzeigename(Baum<AufKunde> baum, int id) => string.Join(' ', baum.Weg(id).Select(k => k.Name));

    /// <summary>Gespeichert wird nur der eigene Teil, auch wenn jemand den ganzen Namen eingibt.</summary>
    private static string OhneNamenVonOben(string name, string oben) =>
        name.StartsWith(oben + " ", StringComparison.OrdinalIgnoreCase) ? name[oben.Length..].Trim() : name;

    private static KundeAngaben Eigene(AufKunde k) => new(k.Kuerzel, k.Ansprechpartner, k.Rechnungsanschrift, k.Lieferanschrift, k.Rechnungsverfahren,
        k.RechnungEmail, k.UstId, k.LieferantenNr, k.Anmerkung);

    internal static KundeAngaben Wirksam(Baum<AufKunde> baum, int id) =>
        baum.Weg(id).Aggregate(new KundeAngaben(), (oben, k) => Eigene(k).Ergaenzt(oben));

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();
}
