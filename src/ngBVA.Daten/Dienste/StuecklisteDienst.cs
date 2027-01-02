using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

public class StuecklisteDienst(BvaDbContext db)
{
    private async Task<Baum<TeiStuecklisteKategorie>> BaumAsync(CancellationToken ct) => new(await db.StuecklisteKategorien.AsNoTracking().ToListAsync(ct));

    public Task<List<StuecklisteKategorieDto>> KategorienAsync(bool auchInaktive = false, CancellationToken ct = default) => db.StuecklisteKategorien
        .Where(k => auchInaktive || k.AktivKz).OrderBy(k => k.Bezeichnung)
        .Select(k => new StuecklisteKategorieDto(k.Id, k.Bezeichnung, k.ParentId, k.AktivKz)).ToListAsync(ct);

    /// <summary>Legt ohne Id an, sonst ändert es. Null, wenn es die Kategorie nicht gibt.</summary>
    public async Task<int?> KategorieSpeichernAsync(int? id, StuecklisteKategorieEingabe e, CancellationToken ct = default)
    {
        var bezeichnung = Pflichtfeld.Pruefen(e.Bezeichnung, "Bezeichnung");
        // Nacheinander, sonst könnten zwei gleichzeitige Änderungen den Baum zu einem Kreis schließen.
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"""LOCK TABLE "teiStuecklisteKategorie" IN SHARE ROW EXCLUSIVE MODE""", ct);
        var kategorie = id is null
            ? db.Add(new TeiStuecklisteKategorie { Bezeichnung = bezeichnung }).Entity
            : await db.StuecklisteKategorien.FindAsync([id], ct);
        if (kategorie is null)
            return null;
        if (e.ParentId is { } parent)
            (await BaumAsync(ct)).EinordnungPruefen(id, parent);
        (kategorie.Bezeichnung, kategorie.ParentId, kategorie.AktivKz) = (bezeichnung, e.ParentId, e.AktivKz ?? kategorie.AktivKz);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return kategorie.Id;
    }

    public Task<List<StuecklisteDto>> ListenAsync(bool auchInaktive = false, CancellationToken ct = default) =>
        AlsDtoAsync(db.Stuecklisten.Where(s => auchInaktive || s.AktivKz).OrderBy(s => s.Bezeichnung), ct);

    public async Task<StuecklisteDto?> HolenAsync(int id, CancellationToken ct = default) =>
        (await AlsDtoAsync(db.Stuecklisten.Where(s => s.Id == id), ct)).SingleOrDefault();

    private async Task<List<StuecklisteDto>> AlsDtoAsync(IQueryable<TeiStueckliste> abfrage, CancellationToken ct)
    {
        var listen = await abfrage.AsNoTracking().ToListAsync(ct);
        var baum = await BaumAsync(ct);
        return listen.ConvertAll(s => new StuecklisteDto(s.Id, s.Bezeichnung, s.Beschreibung, s.AktivKz, s.KategorieId,
            s.KategorieId is { } kategorie ? baum.Pfad(kategorie) : null, s.GeaendertAm));
    }

    /// <summary>Legt eine Position an oder ändert sie. Null, wenn es die Position in dieser Stückliste nicht gibt.</summary>
    public async Task<int?> PositionSpeichernAsync(int stuecklisteId, int? posId, PositionEingabe e, CancellationToken ct = default)
    {
        if (e.Menge <= 0)
            throw new RegelverletzungException("Die Menge muss größer als 0 sein.");
        var pos = posId is null
            ? db.Add(new TeiStuecklistePos { StuecklisteId = stuecklisteId }).Entity
            : await db.StuecklistePositionen.SingleOrDefaultAsync(p => p.StuecklisteId == stuecklisteId && p.Id == posId, ct);
        if (pos is null)
            return null;
        (pos.TeilId, pos.Menge, pos.Position) = (e.TeilId, e.Menge, OhneLeer(e.Position));
        pos.Variante = OhneLeer(e.Variante) is { } variante
            ? (await VariantenAsync(stuecklisteId, posId, ct)).Find(v => v.Equals(variante, StringComparison.CurrentCultureIgnoreCase)) ?? variante
            : null;
        await db.SaveChangesAsync(ct);
        return pos.Id;
    }

    /// <summary>
    /// Bedarf gegen den Bestand: die immer benötigten Teile, mit Variante zusätzlich deren Teile. Je Lagerort ist eine Entnahme
    /// vorgeschlagen. Null, wenn es die Stückliste nicht gibt.
    /// </summary>
    public async Task<List<Verfuegbarkeit>?> VerfuegbarkeitAsync(int stuecklisteId, int anzahl = 1, string? variante = null, CancellationToken ct = default)
    {
        if (anzahl < 1)
            throw new RegelverletzungException("Die Anzahl muss mindestens 1 sein.");
        if (!await db.Stuecklisten.AnyAsync(s => s.Id == stuecklisteId, ct))
            return null;
        variante = OhneLeer(variante);
        if (variante is not null && await VariantenAsync(stuecklisteId, null, ct) is var varianten && !varianten.Contains(variante))
            throw new RegelverletzungException($"Die Variante '{variante}' gibt es in dieser Stückliste nicht. Vorhanden: {(varianten.Count == 0 ? "keine" : string.Join(", ", varianten))}.");

        var bedarf = await db.StuecklistePositionen
            .Where(p => p.StuecklisteId == stuecklisteId && (p.Variante == null || p.Variante == variante))
            .GroupBy(p => new { p.TeilId, p.Teil.Bezeichnung }).Select(g => new { g.Key.TeilId, g.Key.Bezeichnung, Menge = g.Sum(p => p.Menge) })
            .OrderBy(x => x.Bezeichnung).ToListAsync(ct);
        return await GegenBestandAsync(bedarf.ConvertAll(x => (x.TeilId, x.Bezeichnung, x.Menge * anzahl)), ct);
    }

    /// <summary>Vergleicht den Bedarf mit dem Bestand. Jedes Teil darf nur einmal vorkommen.</summary>
    public async Task<List<Verfuegbarkeit>> GegenBestandAsync(List<(int TeilId, string Teil, decimal Benoetigt)> bedarf, CancellationToken ct = default)
    {
        var bestaende = await BestaendeAsync(bedarf.ConvertAll(x => x.TeilId), ct);
        return bedarf.ConvertAll(x =>
        {
            var bestand = bestaende[x.TeilId].Sum(b => b.Menge);
            return new Verfuegbarkeit(x.TeilId, x.Teil, x.Benoetigt, bestand, Math.Max(0, x.Benoetigt - bestand), Vorschlagen([.. bestaende[x.TeilId]], x.Benoetigt));
        });
    }

    /// <summary>Bestand je Teil und Lagerort, nach Lagerort sortiert.</summary>
    private async Task<ILookup<int, TeilBestandZeile>> BestaendeAsync(List<int> teilIds, CancellationToken ct) =>
        (await db.Buchungen.Where(b => teilIds.Contains(b.TeilId))
            .GroupBy(b => new { b.TeilId, b.LagerortId, b.Lagerort.Bezeichnung })
            .Select(g => new { g.Key.TeilId, g.Key.LagerortId, g.Key.Bezeichnung, Menge = g.Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge) })
            .Where(x => x.Menge != 0).OrderBy(x => x.Bezeichnung).ToListAsync(ct))
        .ToLookup(x => x.TeilId, x => new TeilBestandZeile(x.LagerortId, x.Bezeichnung, x.Menge));

    /// <summary>Zuerst die immer benötigten Teile, dann nach Variante, darin nach Position.</summary>
    public async Task<List<DruckPosition>> DruckpositionenAsync(int stuecklisteId, CancellationToken ct = default)
    {
        var positionen = await db.StuecklistePositionen.Where(p => p.StuecklisteId == stuecklisteId)
            .OrderBy(p => p.Variante != null).ThenBy(p => p.Variante).ThenBy(p => p.Position).ThenBy(p => p.Teil.Bezeichnung).ThenBy(p => p.Id)
            .Select(p => new { p.TeilId, p.Position, p.Teil.Bezeichnung, p.Teil.Beschreibung, p.Menge, p.Variante }).ToListAsync(ct);
        var bestaende = await BestaendeAsync([.. positionen.Select(p => p.TeilId).Distinct()], ct);
        return positionen.ConvertAll(p => new DruckPosition(p.Position, p.Bezeichnung, p.Beschreibung,
            [.. bestaende[p.TeilId].OrderByDescending(b => b.Menge).Select(b => b.Lagerort)], p.Menge, p.Variante));
    }

    /// <summary>Der kleinste Bestand, der allein reicht, damit Reste zuerst verbraucht werden. Sonst mehrere ab dem größten, damit es wenige Lagerorte sind.</summary>
    private static List<Entnahmeort> Vorschlagen(List<TeilBestandZeile> bestaende, decimal benoetigt)
    {
        var offen = benoetigt;
        var vorschlag = new Dictionary<int, decimal>();
        var allein = bestaende.Where(b => b.Menge >= benoetigt).MinBy(b => b.Menge);
        IEnumerable<TeilBestandZeile> auswahl = allein is null ? bestaende.OrderByDescending(b => b.Menge) : [allein];
        foreach (var b in auswahl)
        {
            vorschlag[b.LagerortId] = Math.Min(offen, b.Menge);
            offen -= vorschlag[b.LagerortId];
        }
        return bestaende.ConvertAll(b => new Entnahmeort(b.LagerortId, b.Lagerort, b.Menge, vorschlag.GetValueOrDefault(b.LagerortId)));
    }

    /// <summary>Bucht den ganzen Bedarf ab oder nichts. Die Entnahmen müssen je Teil genau den Bedarf ergeben.</summary>
    public async Task AusbuchenAsync(int stuecklisteId, AusbuchungEingabe e, CancellationToken ct = default)
    {
        var benutzer = Pflichtfeld.Pruefen(e.Benutzer, "Benutzer");
        if (e.Entnahmen.Any(x => x.Menge < 0))
            throw new RegelverletzungException("Eine Menge darf nicht negativ sein.");
        var entnahmen = e.Entnahmen.Where(x => x.Menge > 0).GroupBy(x => (x.TeilId, x.LagerortId))
            .Select(g => new Entnahme(g.Key.TeilId, g.Key.LagerortId, g.Sum(x => x.Menge))).ToList();

        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await db.TeileSperrenAsync([.. entnahmen.Select(x => x.TeilId).Distinct()], ct);
        await db.LagerorteSperrenAsync([.. entnahmen.Select(x => x.LagerortId).Distinct()], ct);

        var liste = await db.Stuecklisten.Aktive().SingleOrDefaultAsync(s => s.Id == stuecklisteId, ct)
            ?? throw new RegelverletzungException($"Stückliste {stuecklisteId} ist nicht vorhanden oder inaktiv.");
        var bedarf = (await VerfuegbarkeitAsync(stuecklisteId, e.Anzahl, e.Variante, ct))!;
        if (bedarf.Count == 0)
            throw new RegelverletzungException("Für diese Auswahl enthält die Stückliste keine Teile.");
        if (bedarf.FindAll(x => x.Fehlt > 0) is { Count: > 0 } fehlend)
            throw new RegelverletzungException($"Der Bestand reicht nicht aus für: {string.Join(", ", fehlend.Select(x => x.Teil))}.");
        if (entnahmen.Exists(x => !bedarf.Exists(b => b.TeilId == x.TeilId)))
            throw new RegelverletzungException("Die Stückliste wurde inzwischen geändert. Bitte erneut prüfen.");
        foreach (var teil in bedarf)
        {
            var eigene = entnahmen.FindAll(x => x.TeilId == teil.TeilId);
            if (eigene.Sum(x => x.Menge) is var summe && summe != teil.Benoetigt)
                throw new RegelverletzungException($"Für {teil.Teil} werden {teil.Benoetigt:0.###} benötigt, eingetragen sind {summe:0.###}.");
            foreach (var x in eigene)
                if (teil.Lagerorte.Find(o => o.LagerortId == x.LagerortId) is var ort && (ort?.Bestand ?? 0) < x.Menge)
                    throw new RegelverletzungException($"{teil.Teil}: Am Lagerort {ort?.Lagerort ?? x.LagerortId.ToString()} sind nur {ort?.Bestand ?? 0:0.###} vorhanden.");
        }

        var variante = OhneLeer(e.Variante);
        var bemerkung = $"Stückliste {liste.Id} {liste.Bezeichnung}{(e.Anzahl > 1 ? $", {e.Anzahl}-mal" : null)}{(variante is null ? null : $", Variante {variante}")}"
            + (OhneLeer(e.Bemerkung) is { } zusatz ? $": {zusatz}" : null);
        var zeitpunkt = DateTime.UtcNow;
        db.Buchungen.AddRange(entnahmen.Select(x => BuchungDienst.Neu(x.TeilId, x.LagerortId, Buchungsart.Abgang, x.Menge, benutzer, bemerkung, zeitpunkt)));
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
    }

    private Task<List<string>> VariantenAsync(int stuecklisteId, int? ohnePosId, CancellationToken ct) => db.StuecklistePositionen
        .Where(p => p.StuecklisteId == stuecklisteId && p.Id != ohnePosId && p.Variante != null).Select(p => p.Variante!).Distinct().OrderBy(v => v).ToListAsync(ct);

    private static string? OhneLeer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
