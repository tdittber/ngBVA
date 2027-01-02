using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Komponenten und ihre Vorgänge, vom Eingang bis zum Versand.</summary>
public class LebenslaufDienst(BvaDbContext db)
{
    public async Task<List<LebenslaufDto>> AlleAsync(CancellationToken ct = default) => await LesenAsync(db.Komponenten, ct);

    private async Task<List<LebenslaufDto>> LesenAsync(IQueryable<LblKomponente> abfrage, CancellationToken ct)
    {
        var zeilen = await abfrage.AsNoTracking().OrderBy(k => k.Nummer).Select(k => new
        {
            Satz = k,
            AuftragId = k.AuftragPos == null ? null : (int?)k.AuftragPos.AuftragId,
            AuftragNummer = k.AuftragPos == null ? null : (int?)k.AuftragPos.Auftrag.Nummer,
            Leistung = k.Vorgaenge.Where(v => v.Vorgangsart == Vorgangsart.Eingang).OrderByDescending(v => v.Id).Select(v => v.AuftragPos!.Leistung.Bezeichnung).First(),
            Letzter = k.Vorgaenge.OrderByDescending(v => v.Id).Select(v => new { v.Vorgangsart, v.Zeitpunkt }).First(),
            // Versand und Hinweis ändern den Zustand nicht. Außer der Prüfung hat kein Vorgang ein Ergebnis, danach ist er also nicht definiert.
            Gesamtstatus = k.Vorgaenge.Where(v => v.Vorgangsart != Vorgangsart.Versand && v.Vorgangsart != Vorgangsart.Hinweis).OrderByDescending(v => v.Id).Select(v => v.Pruefstatus).First(),
            Versand = k.Vorgaenge.Where(v => v.Vorgangsart == Vorgangsart.Versand).Max(v => (DateTime?)v.Zeitpunkt),
        }).ToListAsync(ct);
        var kunden = await KundenAsync(ct);
        return zeilen.ConvertAll(z => new LebenslaufDto(z.Satz.Id, z.Satz.Nummer, z.Satz.Kennung, z.Satz.KundeId, KundeDienst.Anzeigename(kunden, z.Satz.KundeId), z.Satz.Seriennummer,
            z.Satz.KlaerungKz, z.Leistung, z.AuftragId, z.AuftragNummer, z.Letzter.Vorgangsart, z.Letzter.Zeitpunkt, z.Versand, z.Gesamtstatus));
    }

    /// <summary>Sucht nach einem gescannten Code oder der eingegebenen Nummer.</summary>
    public async Task<LebenslaufDto> MitCodeAsync(string code, CancellationToken ct = default)
    {
        code = code.Trim().ToUpperInvariant();
        return (await LesenAsync(db.Komponenten.Where(k => k.Kennung == code || k.Nummer == code), ct)).SingleOrDefault()
            ?? throw new RegelverletzungException($"Zum Code „{code}“ gibt es keinen Lebenslauf.");
    }

    /// <summary>Null, wenn es den Lebenslauf nicht gibt.</summary>
    public async Task<LebenslaufDetail?> DetailAsync(int id, CancellationToken ct = default)
    {
        var vorgaenge = await db.Vorgaenge.Where(v => v.KomponenteId == id).OrderByDescending(v => v.Id)
            .Select(v => new VorgangDto(v.Id, v.Vorgangsart, v.Zeitpunkt, v.Benutzer, v.AuftragPos == null ? null : v.AuftragPos.AuftragId,
                v.AuftragPos == null ? null : v.AuftragPos.Auftrag.Nummer, v.AuftragPos == null ? null : v.AuftragPos.Leistung.Bezeichnung,
                v.Fehlerbeschreibung, v.Garantie, v.Beschreibung, new List<DokumentZeile>())).ToListAsync(ct);
        var ids = vorgaenge.ConvertAll(v => v.Id);
        var dokumente = (await db.DokumentZuordnungen.Where(z => z.KlasseId == DokumentKlasse.Vorgang && ids.Contains(z.KlasseKey) && z.Dokument.AktivKz).OrderBy(z => z.DokumentId)
            .Select(z => new { z.KlasseKey, Zeile = new DokumentZeile(z.DokumentId, z.Dokument.Bezeichnung, z.Dokument.Art.IstBild ? DokumentArt.Bild : DokumentArt.Pdf) }).ToListAsync(ct))
            .ToLookup(z => z.KlasseKey, z => z.Zeile);
        // Ohne Vorgang gibt es keine Komponente.
        return vorgaenge.Count == 0 ? null : new(vorgaenge.ConvertAll(v => v with { Dokumente = [.. dokumente[v.Id]] }));
    }

    /// <summary>Kennungen nach Nummer sortiert: alle, die für den Auftrag eingegangen sind, oder die der Lebensläufe.</summary>
    public Task<List<string>> KennungenAsync(int? auftragId, int[] ids, CancellationToken ct = default) => db.Komponenten
        .Where(k => ids.Contains(k.Id) || auftragId != null && k.Vorgaenge.Any(v => v.Vorgangsart == Vorgangsart.Eingang && v.AuftragPos!.AuftragId == auftragId))
        .OrderBy(k => k.Nummer).Select(k => k.Kennung).ToListAsync(ct);

    /// <summary>Vorschlag für die nächsten Nummern von heute. Vergeben werden sie erst beim Eingang.</summary>
    public async Task<List<string>> NummernAsync(int anzahl, CancellationToken ct = default)
    {
        var heute = Zeit.Tag(DateTime.UtcNow);
        var praefix = KomponenteNummer.Praefix(heute);
        return KomponenteNummer.Naechste(heute, await db.Komponenten.Where(k => k.Nummer.StartsWith(praefix)).Select(k => k.Nummer).ToListAsync(ct), anzahl);
    }

    /// <summary>Erfasst alle Komponenten eines Pakets oder keine. Null, wenn es den Auftrag nicht gibt.</summary>
    public async Task<EingangErgebnis?> EingangAsync(int auftragId, EingangEingabe e, CancellationToken ct = default)
    {
        var (benutzer, neue, bekannte) = (Pflichtfeld.Pruefen(e.Benutzer, "Benutzer"), e.Neue ?? [], e.Bekannte ?? []);
        if (neue.Count + bekannte.Count == 0)
            throw new RegelverletzungException("Bitte mindestens eine Komponente erfassen.");

        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await SperrenAsync(ct);
        if (await db.Auftraege.Include(a => a.Positionen).ThenInclude(p => p.Leistung).SingleOrDefaultAsync(a => a.Id == auftragId, ct) is not { } auftrag)
            return null;
        if (AuftragRegeln.Gruppe(auftrag.Status) == AuftragGruppe.Abgeschlossen)
            throw new RegelverletzungException("Der Auftrag ist abgeschlossen. Für einen Eingang bitte zuerst den Status zurücksetzen.");
        var positionen = await ReparaturPositionenAsync(auftrag, [.. neue.Select(n => n.PosId), .. bekannte.Select(b => b.PosId)], ct);
        var (kunden, jetzt) = (await KundenAsync(ct), DateTime.UtcNow);

        await BekannteErfassenAsync(auftrag, bekannte, positionen, benutzer, jetzt, ct);
        var angelegt = await NeueAnlegenAsync(auftrag, neue, positionen, kunden, benutzer, jetzt, ct);

        if (auftrag.Status != AuftragStatus.InArbeit)
            (auftrag.Status, auftrag.StatusSeit) = (AuftragStatus.InArbeit, jetzt);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return new(angelegt.ConvertAll(k => k.Id));
    }

    private async Task<List<LblKomponente>> NeueAnlegenAsync(AufAuftrag auftrag, List<EingangNeu> neue, Dictionary<int, AufAuftragPos> positionen, Baum<AufKunde> kunden,
        string benutzer, DateTime jetzt, CancellationToken ct)
    {
        if (neue.Count == 0)
            return [];
        var kundeKuerzel = KuerzelFuer(KundeDienst.Wirksam(kunden, auftrag.KundeId).Kuerzel, $"beim Kunden „{KundeDienst.Anzeigename(kunden, auftrag.KundeId)}“");

        // Zuerst die Nummern von Hand, damit die übrigen ihnen ausweichen.
        var nummern = neue.ConvertAll(n => string.IsNullOrWhiteSpace(n.Nummer) ? null : KomponenteNummer.Pruefen(n.Nummer));
        var praefix = KomponenteNummer.Praefix(Zeit.Tag(jetzt));
        var vergeben = await db.Komponenten.Where(k => k.Nummer.StartsWith(praefix) || nummern.Contains(k.Nummer)).Select(k => k.Nummer).ToHashSetAsync(ct);
        foreach (var (n, nummer) in neue.Zip(nummern))
            if (!n.VorschlagKz && nummer is not null && !vergeben.Add(nummer))
                throw new RegelverletzungException($"Die Nummer {nummer} ist bereits vergeben.");
        for (var i = 0; i < neue.Count; i++)
            if (neue[i].VorschlagKz && nummern[i] is { } vorschlag && !vergeben.Add(vorschlag))
                nummern[i] = null;
        var freie = new Queue<string>(KomponenteNummer.Naechste(Zeit.Tag(jetzt), vergeben, nummern.Count(n => n is null)));

        return [.. neue.Zip(nummern, (n, vorgegeben) =>
        {
            var leistung = positionen[n.PosId].Leistung;
            var nummer = vorgegeben ?? freie.Dequeue();
            var komponente = db.Add(new LblKomponente
            {
                Nummer = nummer, Kennung = $"{kundeKuerzel}-{KuerzelFuer(leistung.Kuerzel, $"bei der Leistung „{leistung.Bezeichnung}“")}-{nummer}",
                KundeId = auftrag.KundeId, AuftragPosId = n.PosId, ErfasstAm = jetzt,
            }).Entity;
            komponente.Vorgaenge.Add(new() { Vorgangsart = Vorgangsart.Eingang, AuftragPosId = n.PosId, Zeitpunkt = jetzt, Benutzer = benutzer });
            return komponente;
        })];
    }

    /// <summary>Die Komponente darf auch über einen anderen Kunden kommen, z.B. nach einem Weiterverkauf. Kennung und Kunde bleiben dann.</summary>
    private async Task BekannteErfassenAsync(AufAuftrag auftrag, List<EingangBekannt> bekannte, Dictionary<int, AufAuftragPos> positionen,
        string benutzer, DateTime jetzt, CancellationToken ct)
    {
        var ids = bekannte.ConvertAll(b => b.KomponenteId);
        if (ids.Distinct().Count() != ids.Count)
            throw new RegelverletzungException("Eine Komponente ist mehrfach angegeben.");
        var komponenten = await db.Komponenten.Include(k => k.AuftragPos!.Auftrag).Where(k => ids.Contains(k.Id)).ToDictionaryAsync(k => k.Id, ct);
        foreach (var b in bekannte)
        {
            if (!Enum.IsDefined(b.Garantie))
                throw new RegelverletzungException("Die Angabe zur Garantie ist nicht bekannt.");
            if (!komponenten.TryGetValue(b.KomponenteId, out var komponente))
                throw new RegelverletzungException("Die Komponente ist nicht vorhanden.");
            if (komponente.AuftragPos is { } aktuell)
                throw new RegelverletzungException($"{komponente.Kennung} ist noch bei uns, im Auftrag {aktuell.Auftrag.Nummer}.");
            var pos = b.Garantie == Garantie.Ja ? GarantiePosition(auftrag, positionen[b.PosId].LeistungId) : positionen[b.PosId];
            komponente.AuftragPos = pos;
            komponente.Vorgaenge.Add(new() { Vorgangsart = Vorgangsart.Eingang, AuftragPos = pos, Zeitpunkt = jetzt, Benutzer = benutzer, Garantie = b.Garantie });
        }
    }

    /// <summary>Eigene Position am Ende des Auftrags, weil eine Garantie-Leistung nicht berechnet wird. Die Positionen müssen geladen sein.</summary>
    private static AufAuftragPos GarantiePosition(AufAuftrag auftrag, int leistungId)
    {
        var pos = new AufAuftragPos { LeistungId = leistungId, Menge = 1, Preis = 0, Reihenfolge = auftrag.Positionen.Max(p => p.Reihenfolge) + 1 };
        auftrag.Positionen.Add(pos);
        return pos;
    }

    /// <summary>False, wenn es den Lebenslauf nicht gibt.</summary>
    public async Task<bool> SpeichernAsync(int id, LebenslaufEingabe e, CancellationToken ct = default)
    {
        var seriennummer = Text(e.Seriennummer);
        return await db.Komponenten.Where(k => k.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.Seriennummer, seriennummer).SetProperty(k => k.KlaerungKz, e.KlaerungKz), ct) > 0;
    }

    /// <summary>Ändert die Angaben zu einem Eingang. False, wenn es den Vorgang in diesem Lebenslauf nicht gibt.</summary>
    public async Task<bool> EingangAendernAsync(int id, int vorgangId, VorgangEingabe e, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await SperrenAsync(ct);
        if (await VorgangAsync(id, vorgangId, ct) is not { } vorgang)
            return false;
        if (vorgang.Vorgangsart != Vorgangsart.Eingang)
            throw new RegelverletzungException("Diese Angaben gibt es nur bei einem Eingang.");
        if (vorgang.Garantie != e.Garantie)
            await GarantieAendernAsync(vorgang, e.Garantie, ct);
        vorgang.Fehlerbeschreibung = Text(e.Fehlerbeschreibung);
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return true;
    }

    /// <summary>Liefert die Id des neuen Vorgangs. Null, wenn es den Lebenslauf nicht gibt.</summary>
    public async Task<int?> HinweisAnlegenAsync(int id, HinweisEingabe e, CancellationToken ct = default)
    {
        var (text, benutzer) = (Text(Pflichtfeld.Pruefen(e.Text, "Hinweis")), Pflichtfeld.Pruefen(e.Benutzer, "Benutzer"));
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await SperrenAsync(ct);
        if (!await db.Komponenten.AnyAsync(k => k.Id == id, ct))
            return null;
        var vorgang = db.Add(new LblVorgang { KomponenteId = id, Vorgangsart = Vorgangsart.Hinweis, Beschreibung = text, Zeitpunkt = DateTime.UtcNow, Benutzer = benutzer }).Entity;
        await db.SaveChangesAsync(ct);
        await transaktion.CommitAsync(ct);
        return vorgang.Id;
    }

    private async Task GarantieAendernAsync(LblVorgang vorgang, Garantie? garantie, CancellationToken ct)
    {
        if (garantie is { } g && !Enum.IsDefined(g))
            throw new RegelverletzungException("Die Angabe zur Garantie ist nicht bekannt.");
        // Die ursprüngliche Position ist danach nicht mehr bekannt.
        if (vorgang.Garantie == Garantie.Ja)
            throw new RegelverletzungException("Für die Garantie gibt es schon eine eigene Position. Zum Ändern bitte den Eingang zurücknehmen und neu erfassen.");
        if (garantie == Garantie.Ja)
        {
            AbgeschlossenPruefen(vorgang);
            var letzterEingang = await db.Vorgaenge.Where(v => v.KomponenteId == vorgang.KomponenteId && v.Vorgangsart == Vorgangsart.Eingang).MaxAsync(v => v.Id, ct);
            if (vorgang.Komponente.AuftragPosId is null || letzterEingang != vorgang.Id)
                throw new RegelverletzungException("Die Komponente ist nicht mehr bei uns. Eine Garantie-Position kann dafür nicht mehr angelegt werden.");
            var auftrag = vorgang.AuftragPos!.Auftrag;
            await db.Entry(auftrag).Collection(a => a.Positionen).LoadAsync(ct);
            vorgang.AuftragPos = vorgang.Komponente.AuftragPos = GarantiePosition(auftrag, vorgang.AuftragPos.LeistungId);
        }
        vorgang.Garantie = garantie;
    }

    /// <summary>
    /// Nimmt eine Fehlerfassung zurück. Ohne Vorgang entfällt auch die Komponente. False, wenn es den Vorgang in diesem Lebenslauf nicht gibt.
    /// </summary>
    public async Task<bool> VorgangZuruecknehmenAsync(int id, int vorgangId, CancellationToken ct = default)
    {
        await using var transaktion = await db.Database.BeginTransactionAsync(ct);
        await SperrenAsync(ct);
        if (await VorgangAsync(id, vorgangId, ct) is not { } vorgang)
            return false;
        if (!LebenslaufRegeln.Zuruecknehmbar(vorgang.Vorgangsart) || await db.Vorgaenge.AnyAsync(v => v.KomponenteId == id && v.Id > vorgangId, ct))
            throw new RegelverletzungException("Nur der letzte Vorgang kann zurückgenommen werden, und nur ein Eingang, Versand oder Hinweis.");
        AbgeschlossenPruefen(vorgang);

        // Ein Hinweis ändert nichts daran, ob die Komponente bei uns ist.
        if (vorgang.Vorgangsart != Vorgangsart.Hinweis)
            vorgang.Komponente.AuftragPosId = vorgang.Vorgangsart == Vorgangsart.Versand ? vorgang.AuftragPosId : null;
        db.Remove(vorgang);
        // Die eigens angelegte Position würde sonst leer stehen bleiben und beim nächsten Eingang eine neue Nummer vorschlagen.
        if (vorgang is { Vorgangsart: Vorgangsart.Eingang, Garantie: Garantie.Ja, AuftragPos: { Menge: 1, Preis: 0 } pos }
            && !await db.Vorgaenge.AnyAsync(v => v.AuftragPosId == pos.Id && v.Id != vorgangId, ct))
            db.Remove(pos);
        if (!await db.Vorgaenge.AnyAsync(v => v.KomponenteId == id && v.Id != vorgangId, ct))
            db.Remove(vorgang.Komponente);
        await db.SaveChangesAsync(ct);
        await db.Dokumente.Where(d => d.Zuordnungen.Any(z => z.KlasseId == DokumentKlasse.Vorgang && z.KlasseKey == vorgangId))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.AktivKz, false), ct);
        await transaktion.CommitAsync(ct);
        return true;
    }

    /// <summary>
    /// Bucht den Versand aller Komponenten des Auftrags, wenn der neue Status das verlangt. Läuft in der Transaktion des Aufrufers.
    /// </summary>
    internal async Task StatuswechselAsync(int auftragId, AuftragStatus neu, string? benutzer, CancellationToken ct)
    {
        if (!AuftragRegeln.MitVersand(neu) && neu != AuftragStatus.Storniert)
            return;
        await SperrenAsync(ct);
        var komponenten = await db.Komponenten.Where(k => k.AuftragPos!.AuftragId == auftragId).ToListAsync(ct);
        if (komponenten.Count == 0)
            return;
        if (neu == AuftragStatus.Storniert)
            throw new RegelverletzungException($"Der Auftrag kann nicht storniert werden, weil noch bei uns sind: {string.Join(", ", komponenten.Select(k => k.Kennung))}.");
        var (name, jetzt) = (Pflichtfeld.Pruefen(benutzer, "Benutzer"), DateTime.UtcNow);
        foreach (var komponente in komponenten)
        {
            komponente.Vorgaenge.Add(new() { Vorgangsart = Vorgangsart.Versand, AuftragPosId = komponente.AuftragPosId, Zeitpunkt = jetzt, Benutzer = name });
            komponente.AuftragPosId = null;
        }
    }

    private Task<LblVorgang?> VorgangAsync(int id, int vorgangId, CancellationToken ct) =>
        db.Vorgaenge.Include(v => v.Komponente).Include(v => v.AuftragPos!.Auftrag).SingleOrDefaultAsync(v => v.Id == vorgangId && v.KomponenteId == id, ct);

    private static void AbgeschlossenPruefen(LblVorgang vorgang)
    {
        if (vorgang.AuftragPos?.Auftrag is { } auftrag && AuftragRegeln.Gruppe(auftrag.Status) == AuftragGruppe.Abgeschlossen)
            throw new RegelverletzungException($"Der Auftrag {auftrag.Nummer} ist abgeschlossen. Bitte zuerst seinen Status zurücksetzen.");
    }

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n").Trim();

    /// <summary>Die Positionen des Auftrags nach Id. Die benötigten müssen dazugehören und eine Reparatur sein.</summary>
    private async Task<Dictionary<int, AufAuftragPos>> ReparaturPositionenAsync(AufAuftrag auftrag, int[] benoetigt, CancellationToken ct)
    {
        var (positionen, kategorien) = (auftrag.Positionen.ToDictionary(p => p.Id), new Baum<AufLeistungKategorie>(await db.LeistungKategorien.AsNoTracking().ToListAsync(ct)));
        foreach (var id in benoetigt.Distinct())
        {
            if (!positionen.TryGetValue(id, out var pos))
                throw new RegelverletzungException("Eine Position gehört nicht zu diesem Auftrag.");
            if (LeistungDienst.Art(kategorien, pos.Leistung.KategorieId) != Leistungsart.Reparatur)
                throw new RegelverletzungException($"„{pos.Leistung.Bezeichnung}“ ist keine Reparatur. Einen Lebenslauf gibt es nur bei Reparaturen.");
        }
        return positionen;
    }

    /// <summary>Ältere Kürzel können noch Umlaute enthalten.</summary>
    private static string KuerzelFuer(string? wert, string wo)
    {
        try
        {
            return Kuerzel.Pruefen(wert) ?? throw new RegelverletzungException($"Für die Kennung fehlt das Kürzel {wo}.");
        }
        catch (RegelverletzungException) when (!string.IsNullOrWhiteSpace(wert))
        {
            throw new RegelverletzungException($"Das Kürzel „{wert}“ {wo} passt nicht in die Kennung. Erlaubt sind nur die Buchstaben A–Z und Ziffern.");
        }
    }

    private async Task<Baum<AufKunde>> KundenAsync(CancellationToken ct) => new(await db.Kunden.AsNoTracking().ToListAsync(ct));

    /// <summary>Nacheinander, damit keine Nummer und kein Vorgang doppelt entsteht. Lesen bleibt möglich.</summary>
    private Task SperrenAsync(CancellationToken ct) => db.Database.ExecuteSqlAsync($"""LOCK TABLE "lblKomponente" IN SHARE ROW EXCLUSIVE MODE""", ct);
}
