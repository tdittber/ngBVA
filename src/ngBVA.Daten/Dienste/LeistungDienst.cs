using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class LeistungDienst(BvaDbContext db)
{
    private static readonly StringComparer _deutsch = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    /// <summary>Alle Kategorien mit den Abfragen, die den ganzen Baum brauchen.</summary>
    private sealed class Baum(List<AufLeistungKategorie> kategorien)
    {
        private readonly Dictionary<int, AufLeistungKategorie> _nachId = kategorien.ToDictionary(k => k.Id);

        public IEnumerable<AufLeistungKategorie> Alle => kategorien;
        public AufLeistungKategorie? Finden(int id) => _nachId.GetValueOrDefault(id);
        public Leistungsart Art(int id) => Weg(id).First().Leistungsart!.Value;
        public string Pfad(int id) => string.Join(" / ", Weg(id).Select(k => k.Bezeichnung));

        /// <summary>Die Kategorie selbst und alle darunter.</summary>
        public HashSet<int> MitUntergeordneten(int id) => [.. kategorien.Where(k => Weg(k.Id).Any(w => w.Id == id)).Select(k => k.Id)];

        // Von der obersten Kategorie bis zu dieser.
        private IEnumerable<AufLeistungKategorie> Weg(int id)
        {
            var weg = new Stack<AufLeistungKategorie>();
            for (int? naechste = id; naechste is { } n; naechste = _nachId[n].ParentId)
                weg.Push(_nachId[n]);
            return weg;
        }
    }

    private async Task<Baum> BaumAsync(CancellationToken ct) => new(await db.LeistungKategorien.AsNoTracking().ToListAsync(ct));

    public async Task<List<LeistungKategorieDto>> KategorienAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var baum = await BaumAsync(ct);
        return [.. baum.Alle.Where(k => auchInaktive || k.AktivKz).OrderBy(k => k.Bezeichnung, _deutsch)
            .Select(k => new LeistungKategorieDto(k.Id, k.Bezeichnung, k.ParentId, baum.Art(k.Id), k.AktivKz))];
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es die Kategorie nicht gibt.</summary>
    public async Task<int?> KategorieSpeichernAsync(int? id, LeistungKategorieEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        // Nacheinander, sonst könnten zwei gleichzeitige Änderungen den Baum zu einem Kreis schließen.
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""LOCK TABLE "aufLeistungKategorie" IN SHARE ROW EXCLUSIVE MODE""", ct);
        var baum = await BaumAsync(ct);
        if (id is { } vorhanden && baum.Finden(vorhanden) is null)
            return null;

        Leistungsart art;
        if (e.ParentId is { } parent)
        {
            if (baum.Finden(parent) is null)
                throw new RegelverletzungException("Die übergeordnete Kategorie ist nicht vorhanden.");
            if (id is { } selbst && baum.MitUntergeordneten(selbst).Contains(parent))
                throw new RegelverletzungException("Eine Kategorie kann nicht unter sich selbst eingeordnet werden.");
            art = baum.Art(parent);
        }
        else
            art = e.Leistungsart is { } gewaehlt && Enum.IsDefined(gewaehlt) ? gewaehlt : throw new RegelverletzungException("Bitte für eine oberste Kategorie die Leistungsart wählen.");

        AufLeistungKategorie kategorie;
        if (id is { } alt)
        {
            var betroffen = baum.MitUntergeordneten(alt);
            if (baum.Art(alt) != art && await db.Leistungen.AnyAsync(l => betroffen.Contains(l.KategorieId), ct))
                throw new RegelverletzungException("Die Leistungsart kann nicht mehr geändert werden, weil es in der Kategorie schon Leistungen gibt.");
            kategorie = (await db.LeistungKategorien.FindAsync([alt], ct))!;
        }
        else
            kategorie = db.Add(new AufLeistungKategorie { Bezeichnung = bezeichnung }).Entity;
        (kategorie.Bezeichnung, kategorie.ParentId, kategorie.Leistungsart) = (bezeichnung, e.ParentId, e.ParentId is null ? art : null);
        kategorie.AktivKz = e.AktivKz ?? kategorie.AktivKz;
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return kategorie.Id;
    }

    public async Task<List<LeistungDto>> LeistungenAsync(bool auchInaktive = false, CancellationToken ct = default)
    {
        var leistungen = await db.Leistungen.AsNoTracking().Where(l => auchInaktive || l.AktivKz).ToListAsync(ct);
        var baum = await BaumAsync(ct);
        return [.. leistungen.OrderBy(l => l.Bezeichnung, _deutsch).Select(l => new LeistungDto(l.Id, l.Bezeichnung, l.KategorieId, baum.Pfad(l.KategorieId),
            baum.Art(l.KategorieId), l.Preis, l.Rechnungstext, l.Lieferscheintext, l.ReparaturText, l.StuecklisteId, l.Reihenfolge, l.AktivKz))];
    }

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es die Leistung nicht gibt.</summary>
    public async Task<int?> LeistungSpeichernAsync(int? id, LeistungEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        if (e.Preis is < 0 or > LeistungRegeln.MaxPreis)
            throw new RegelverletzungException("Der Preis muss zwischen 0 und 9.999.999,99 € liegen.");
        if (decimal.Round(e.Preis, 2) != e.Preis)
            throw new RegelverletzungException("Der Preis darf höchstens zwei Nachkommastellen haben.");

        var leistung = id is null ? null : await db.Leistungen.FindAsync([id], ct);
        if (id is not null && leistung is null)
            return null;
        var baum = await BaumAsync(ct);
        if (baum.Finden(e.KategorieId) is null)
            throw new RegelverletzungException("Bitte eine Kategorie wählen.");
        var (art, reparaturText) = (baum.Art(e.KategorieId), Text(e.ReparaturText));
        if (reparaturText is not null && !LeistungRegeln.MitReparaturText(art))
            throw new RegelverletzungException($"Bei der Leistungsart {art} gibt es keinen Reparatur-Text. Bitte das Feld leeren oder eine andere Kategorie wählen.");
        if (e.StuecklisteId is not null && !LeistungRegeln.MitStueckliste(art))
            throw new RegelverletzungException($"Bei der Leistungsart {art} gibt es keine Stückliste. Bitte die Auswahl entfernen oder eine andere Kategorie wählen.");

        leistung ??= db.Add(new AufLeistung { Bezeichnung = bezeichnung }).Entity;
        (leistung.Bezeichnung, leistung.KategorieId, leistung.Preis) = (bezeichnung, e.KategorieId, e.Preis);
        (leistung.Rechnungstext, leistung.Lieferscheintext, leistung.ReparaturText) = (Text(e.Rechnungstext), Text(e.Lieferscheintext), reparaturText);
        (leistung.StuecklisteId, leistung.Reihenfolge, leistung.AktivKz) = (e.StuecklisteId, e.Reihenfolge, e.AktivKz ?? leistung.AktivKz);
        await db.SaveChangesAsync(ct);
        return leistung.Id;

        static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();
    }

    /// <summary>Aktive Leistungen der Kategorie und aller darunter, ohne Kategorie alle. Null, wenn es die Kategorie nicht gibt.</summary>
    public async Task<(string? Kategorie, List<PreislistePosition> Positionen)?> PreislisteAsync(int? kategorieId, CancellationToken ct = default)
    {
        var baum = await BaumAsync(ct);
        if (kategorieId is { } id && baum.Finden(id) is null)
            return null;
        var gewaehlt = kategorieId is { } k ? baum.MitUntergeordneten(k) : null;
        var leistungen = await db.Leistungen.AsNoTracking().Aktive().Where(l => gewaehlt == null || gewaehlt.Contains(l.KategorieId)).ToListAsync(ct);
        return (kategorieId is { } gesucht ? baum.Finden(gesucht)!.Bezeichnung : null,
            [.. leistungen.OrderBy(l => l.Reihenfolge ?? int.MaxValue).ThenBy(l => l.Bezeichnung, _deutsch)
                .Select(l => new PreislistePosition(l.Bezeichnung, baum.Finden(l.KategorieId)!.Bezeichnung, l.ReparaturText, l.Preis))]);
    }
}
