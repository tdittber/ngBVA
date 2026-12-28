using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Ordner, in dem die Dateien liegen. Die Datenbank kennt nur die relativen Pfade.</summary>
public record DokumentAblage(string Ordner);

public class DokumentDienst(BvaDbContext db, DokumentAblage ablage)
{
    /// <summary>Legt Datei und Dokument an und ordnet es dem Teil zu. Liefert die Id des Dokuments.</summary>
    public async Task<int> AnlegenAsync(int teilId, string name, DokumentArt art, Stream daten, string? benutzer = null, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        if (!await db.Teile.AnyAsync(t => t.Id == teilId, ct))
            throw new RegelverletzungException($"Teil {teilId} ist nicht vorhanden.");
        var istBild = art == DokumentArt.Bild;
        var dokArt = await db.DokumentArten.Aktive().Where(a => a.IstBild == istBild).OrderBy(a => a.Id).FirstOrDefaultAsync(ct)
            ?? throw new RegelverletzungException("Es gibt keine passende Dokumentart.");

        var inhalt = await LesenAsync(daten, ct);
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
            dokument.Zuordnungen.Add(new DokDok2Tab { KlasseId = DokumentKlasse.Teil, KlasseKey = teilId });
            db.Dokumente.Add(dokument);
            await db.SaveChangesAsync(ct);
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

    public async Task<bool> UmbenennenAsync(int id, string name, CancellationToken ct = default)
    {
        name = Pflichtfeld.Pruefen(name, "Name");
        return await db.Dokumente.Aktive().Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.Bezeichnung, name), ct) > 0;
    }

    /// <summary>Wie bei allen Stammdaten wird nur das Kennzeichen gesetzt. Die Datei bleibt in der Ablage.</summary>
    public async Task<bool> DeaktivierenAsync(int id, CancellationToken ct = default) =>
        await db.Dokumente.Aktive().Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.AktivKz, false), ct) > 0;

    private static async Task<byte[]> LesenAsync(Stream daten, CancellationToken ct)
    {
        using var ziel = new MemoryStream();
        var puffer = new byte[81920];
        for (int n; (n = await daten.ReadAsync(puffer, ct)) > 0;)
        {
            if (ziel.Length + n > DokumentGrenzen.MaxBytes)
                throw new RegelverletzungException($"Die Datei ist größer als {DokumentGrenzen.MaxMegabyte} MB.");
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
