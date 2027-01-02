using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Ordner, in dem die Dateien liegen. Die Datenbank kennt nur die relativen Pfade.</summary>
public record DokumentAblage(string Ordner);

public class DokumentDienst(BvaDbContext db, DokumentAblage ablage, PruefplanDienst pruefplaene)
{
    /// <summary>Legt Datei und Dokument an und ordnet es dem Teil zu. Liefert die Id des Dokuments.</summary>
    public async Task<int> AnlegenAsync(int teilId, string name, DokumentArt art, Stream daten, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        if (!await db.Teile.AnyAsync(t => t.Id == teilId, ct))
            throw new RegelverletzungException($"Teil {teilId} ist nicht vorhanden.");
        return await AnlegenAsync(DokumentKlasse.Teil, teilId, name, art, daten, DokumentGrenzen.MaxMegabyte, benutzer, ct);
    }

    /// <summary>Legt Datei und Dokument an und ordnet es dem Auftrag zu. Liefert die Id des Dokuments.</summary>
    public async Task<int> FuerAuftragAnlegenAsync(int auftragId, string name, DokumentArt art, Stream daten, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        if (!await db.Auftraege.AnyAsync(a => a.Id == auftragId, ct))
            throw new RegelverletzungException("Der Auftrag ist nicht vorhanden.");
        return await AnlegenAsync(DokumentKlasse.Auftrag, auftragId, name, art, daten, DokumentGrenzen.MaxMegabyte, benutzer, ct);
    }

    /// <summary>Ordnet das Dokument dem Vorgang eines Lebenslaufs zu. Null, wenn es ihn dort nicht gibt.</summary>
    public async Task<int?> FuerVorgangAnlegenAsync(int komponenteId, int vorgangId, string name, DokumentArt art, Stream daten, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        return await db.Vorgaenge.AnyAsync(v => v.Id == vorgangId && v.KomponenteId == komponenteId, ct)
            ? await AnlegenAsync(DokumentKlasse.Vorgang, vorgangId, name, art, daten, DokumentGrenzen.MaxMegabyte, benutzer, ct) : null;
    }

    /// <summary>Ordnet das Dokument dem Prüfplan einer Leistung oder einem seiner Schritte zu. Null, wenn es ihn noch nicht gibt.</summary>
    public async Task<int?> FuerPruefplanAnlegenAsync(int leistungId, int? schrittId, string name, DokumentArt art, Stream daten, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        if (await pruefplaene.DokumentZielAsync(leistungId, schrittId, ct) is not { } ziel)
            return null;
        benutzer = Pflichtfeld.Pruefen(benutzer, "Benutzer");
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        return await AnlegenAsync(schrittId is null ? DokumentKlasse.Pruefplan : DokumentKlasse.Pruefschritt, ziel, name, art, daten, DokumentGrenzen.MaxMegabyte, benutzer, ct, async id =>
        {
            await pruefplaene.DokumentGeaendertAsync(id, benutzer, ct);
            await transaktion.CommitAsync(ct);
        });
    }

    /// <summary>Ersetzt das Logo eines Drucklayouts. False, wenn es das Layout nicht gibt.</summary>
    public async Task<bool> LogoSetzenAsync(int layoutId, Stream daten, CancellationToken ct = default)
    {
        if (await db.Drucklayouts.Where(l => l.Id == layoutId).Select(l => l.Bezeichnung).SingleOrDefaultAsync(ct) is not { } bezeichnung)
            return false;
        // Erst das neue anlegen, damit bei einer abgelehnten Datei das bisherige bleibt.
        var id = await AnlegenAsync(DokumentKlasse.Drucklayout, layoutId, $"Logo {bezeichnung}", DokumentArt.Bild, daten, DruckTexte.MaxLogoMegabyte, null, ct);
        await LogosDeaktivierenAsync(layoutId, id, ct);
        return true;
    }

    public async Task<bool> LogoEntfernenAsync(int layoutId, CancellationToken ct = default) => await LogosDeaktivierenAsync(layoutId, null, ct) > 0;

    private Task<int> LogosDeaktivierenAsync(int layoutId, int? ausser, CancellationToken ct) => db.Dokumente.Aktive()
        .Where(d => d.Id != ausser && d.Zuordnungen.Any(z => z.KlasseId == DokumentKlasse.Drucklayout && z.KlasseKey == layoutId))
        .ExecuteUpdateAsync(s => s.SetProperty(d => d.AktivKz, false), ct);

    /// <summary>Scheitert das Speichern oder der Abschluss, wird die Datei wieder gelöscht.</summary>
    private async Task<int> AnlegenAsync(DokumentKlasse klasse, int key, string name, DokumentArt art, Stream daten, int maxMegabyte, string? benutzer, CancellationToken ct, Func<int, Task>? abschluss = null)
    {
        var istBild = art == DokumentArt.Bild;
        var dokArt = await db.DokumentArten.Aktive().Where(a => a.IstBild == istBild).OrderBy(a => a.Id).FirstOrDefaultAsync(ct)
            ?? throw new RegelverletzungException("Es gibt keine passende Dokumentart.");

        var inhalt = await LesenAsync(daten, maxMegabyte, ct);
        // Der Inhalt entscheidet, nicht die Dateiendung. So wird nie etwas anderes als Bild oder PDF ausgeliefert.
        var endung = Endung(inhalt);
        if (endung is null || (endung == ".pdf") == istBild)
            throw new RegelverletzungException(istBild ? "Die Datei ist kein Bild im Format JPG, PNG oder WebP." : "Die Datei ist kein PDF.");

        // Eigener Dateiname, damit gleiche Namen und Sonderzeichen keine Rolle spielen.
        var pfad = $"{(istBild ? "Bild" : "Dokument")}/{Guid.NewGuid():N}{endung}";
        var datei = Path.Combine(ablage.Ordner, pfad);
        Directory.CreateDirectory(Path.GetDirectoryName(datei)!);
        await File.WriteAllBytesAsync(datei, inhalt, ct);
        try
        {
            var dokument = new DokDokument { ArtId = dokArt.Id, Bezeichnung = name, DokPfad = pfad, Zeitstempel = DateTime.UtcNow, Benutzer = benutzer };
            dokument.Zuordnungen.Add(new DokDok2Tab { KlasseId = klasse, KlasseKey = key });
            db.Dokumente.Add(dokument);
            await db.SaveChangesAsync(ct);
            if (abschluss is not null)
                await abschluss(dokument.Id);
            return dokument.Id;
        }
        catch
        {
            File.Delete(datei);
            throw;
        }
    }

    /// <summary>Voller Pfad, Inhaltstyp und Dateiname. Null, wenn Dokument oder Datei fehlen.</summary>
    public async Task<(string Datei, string Typ, string Name)?> DateiAsync(int id, CancellationToken ct = default)
    {
        var dokument = await db.Dokumente.Aktive().Where(d => d.Id == id).Select(d => new { d.Bezeichnung, d.DokPfad }).SingleOrDefaultAsync(ct);
        if (dokument is null)
            return null;
        var datei = Path.GetFullPath(Path.Combine(ablage.Ordner, dokument.DokPfad));
        var endung = Path.GetExtension(datei);
        var typ = endung switch { ".pdf" => "application/pdf", ".jpg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null };
        return typ is not null && File.Exists(datei) ? (datei, typ, dokument.Bezeichnung + endung) : null;
    }

    /// <summary>Der Benutzer ist nur bei Dokumenten eines Prüfplans nötig, ebenso beim Deaktivieren.</summary>
    public async Task<bool> UmbenennenAsync(int id, string name, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await pruefplaene.DokumentGeaendertAsync(id, benutzer, ct);
        var gefunden = await db.Dokumente.Aktive().Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.Bezeichnung, name), ct) > 0;
        await transaktion.CommitAsync(ct);
        return gefunden;
    }

    /// <summary>Wie bei allen Stammdaten wird nur das Kennzeichen gesetzt. Die Datei bleibt in der Ablage.</summary>
    public async Task<bool> DeaktivierenAsync(int id, string? benutzer = null, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await pruefplaene.DokumentGeaendertAsync(id, benutzer, ct);
        var gefunden = await db.Dokumente.Aktive().Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.AktivKz, false), ct) > 0;
        await transaktion.CommitAsync(ct);
        return gefunden;
    }

    private static async Task<byte[]> LesenAsync(Stream daten, int maxMegabyte, CancellationToken ct)
    {
        using var ziel = new MemoryStream();
        var puffer = new byte[81920];
        for (int n; (n = await daten.ReadAsync(puffer, ct)) > 0;)
        {
            if (ziel.Length + n > maxMegabyte * 1024 * 1024)
                throw new RegelverletzungException($"Die Datei ist größer als {maxMegabyte} MB.");
            ziel.Write(puffer, 0, n);
        }
        return ziel.ToArray();
    }

    private static string? Endung(ReadOnlySpan<byte> inhalt)
    {
        if (inhalt.StartsWith("%PDF-"u8))
            return ".pdf";
        if (inhalt.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
            return ".jpg";
        if (inhalt.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G']))
            return ".png";
        if (inhalt.Length > 12 && inhalt.StartsWith("RIFF"u8) && inhalt[8..].StartsWith("WEBP"u8))
            return ".webp";
        return null;
    }
}
