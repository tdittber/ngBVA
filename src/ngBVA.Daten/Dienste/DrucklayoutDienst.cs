using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public partial class DrucklayoutDienst(BvaDbContext db)
{
    public Task<List<DrucklayoutDto>> AlleAsync(bool auchInaktive = false, CancellationToken ct = default) =>
        AlsDto(db.Drucklayouts.Where(l => auchInaktive || l.AktivKz).OrderBy(l => l.Dokument != null).ThenBy(l => l.Bezeichnung)).ToListAsync(ct);

    public Task<DrucklayoutDto?> HolenAsync(int id, CancellationToken ct = default) =>
        AlsDto(db.Drucklayouts.Where(l => l.Id == id)).SingleOrDefaultAsync(ct);

    /// <summary>Das eigene Layout des Dokuments, sonst der Standard.</summary>
    public Task<DrucklayoutDto> FuerAsync(DruckDokument dokument, CancellationToken ct = default) =>
        AlsDto(db.Drucklayouts.Aktive().Where(l => l.Dokument == dokument || l.Dokument == null).OrderBy(l => l.Dokument == null)).FirstAsync(ct);

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es das Layout nicht gibt.</summary>
    public async Task<int?> SpeichernAsync(int? id, DrucklayoutEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        DrkLayout? layout;
        if (id is null)
        {
            if (e.Dokument is null)
                throw new RegelverletzungException("Bitte ein Dokument wählen. Den Standard gibt es schon.");
            layout = db.Add(new DrkLayout { Bezeichnung = bezeichnung, Dokument = e.Dokument }).Entity;
        }
        else
        {
            layout = await db.Drucklayouts.FindAsync([id], ct);
            if (layout is null)
                return null;
            if (layout.Dokument is null && e.AktivKz == false)
                throw new RegelverletzungException("Das Standardlayout kann nicht deaktiviert werden.");
        }
        // Der Briefkopf ist Teil des Inhalts, dort sind die Seitenzahlen nicht bekannt.
        if (e.KopfErsteSeiteKz && new[] { e.KopfLinks, e.KopfMitte, e.KopfRechts }.Any(t => t?.Contains("{Seite}") == true || t?.Contains("{Seiten}") == true))
            throw new RegelverletzungException("In einem Kopf nur auf der ersten Seite sind {Seite} und {Seiten} nicht möglich.");
        layout.Bezeichnung = bezeichnung;
        layout.KopfErsteSeiteKz = e.KopfErsteSeiteKz;
        (layout.KopfLinks, layout.KopfMitte, layout.KopfRechts) = (Text(e.KopfLinks), Text(e.KopfMitte), Text(e.KopfRechts));
        (layout.FussLinks, layout.FussMitte, layout.FussRechts) = (Text(e.FussLinks), Text(e.FussMitte), Text(e.FussRechts));
        layout.AktivKz = e.AktivKz ?? layout.AktivKz;
        await db.SaveChangesAsync(ct);
        return layout.Id;
    }

    private static string? Text(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        text = text.ReplaceLineEndings("\n").Trim();
        if (text.Length > DruckTexte.MaxZeichen || text.Count(c => c == '\n') >= DruckTexte.MaxZeilen)
            throw new RegelverletzungException($"Ein Textfeld darf höchstens {DruckTexte.MaxZeichen} Zeichen und {DruckTexte.MaxZeilen} Zeilen haben.");
        if (Klammern().Matches(text).Select(m => m.Groups[1].Value).FirstOrDefault(p => !DruckTexte.Platzhalter.Contains(p)) is { } unbekannt)
            throw new RegelverletzungException($"Den Platzhalter {{{unbekannt}}} gibt es nicht. Möglich sind: {string.Join(", ", DruckTexte.Platzhalter.Select(p => $"{{{p}}}"))}.");
        return text;
    }

    [GeneratedRegex(@"\{([^{}]*)\}")]
    private static partial Regex Klammern();

    private IQueryable<DrucklayoutDto> AlsDto(IQueryable<DrkLayout> layouts) => layouts.Select(l => new DrucklayoutDto(l.Id, l.Bezeichnung, l.Dokument,
        l.KopfLinks, l.KopfMitte, l.KopfRechts, l.FussLinks, l.FussMitte, l.FussRechts, l.AktivKz,
        db.DokumentZuordnungen.Where(z => z.KlasseId == DokumentKlasse.Drucklayout && z.KlasseKey == l.Id && z.Dokument.AktivKz)
            .OrderByDescending(z => z.DokumentId).Select(z => (int?)z.DokumentId).FirstOrDefault(), l.KopfErsteSeiteKz));
}
