using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using ngBVA.Daten;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Service;

[McpServerToolType]
public class TeileWerkzeuge(BvaDbContext db, TeileDienst teile, MerkmalDienst merkmale, BuchungDienst buchungen)
{
    [McpServerTool(Name = "teile_suchen", ReadOnly = true)]
    [Description("Sucht aktive Teile nach Text, Teile-Familie (einschließlich untergeordneter) und Merkmalen. Liefert Bestand und Mangel.")]
    public Task<TeileSeite> TeileSuchen(
        CancellationToken ct,
        [Description("Teiltext in Bezeichnung oder Beschreibung")] string? text = null,
        [Description("Id aus familien_auflisten")] int? familieId = null,
        [Description("Filter je Merkmal; Merkmal-Ids aus merkmale_der_familie. von/bis gelten in der Einheit einheitId, ohne Angabe in der Basiseinheit mit Faktor 1")] MerkmalFilter[]? merkmalFilter = null,
        int seite = 1, int seitenGroesse = 50) =>
        AusfuehrenAsync(() => teile.SuchenAsync(new(text, familieId, merkmalFilter, false, seite, seitenGroesse), ct));

    [McpServerTool(Name = "teil_details", ReadOnly = true)]
    [Description("Merkmale, Bestand je Lagerort, Lieferanten, Stücklisten und Namen der Dokumente eines Teils.")]
    public Task<TeilDetail> TeilDetails(int teilId, CancellationToken ct) =>
        AusfuehrenAsync(async () => await teile.DetailAsync(teilId, ct) ?? throw new McpException($"Teil {teilId} ist nicht vorhanden."));

    [McpServerTool(Name = "familien_auflisten", ReadOnly = true)]
    [Description("Alle aktiven Teile-Familien mit übergeordneter Familie.")]
    public Task<List<FamilieDto>> FamilienAuflisten(CancellationToken ct) =>
        db.Familien.Aktive().OrderBy(f => f.Bezeichnung).Select(f => new FamilieDto(f.Id, f.Bezeichnung, f.ParentId, f.AktivKz)).ToListAsync(ct);

    public record MerkmalMitWerten(int Id, string Bezeichnung, MerkmalTyp Typ, List<EinheitDto> Einheiten, int? StandardEinheitId, List<KatalogwertDto> Katalogwerte);

    [McpServerTool(Name = "merkmale_der_familie", ReadOnly = true)]
    [Description("Merkmale einer Teile-Familie einschließlich der geerbten, bei attributiven Merkmalen mit den Katalogwerten, bei variablen mit den möglichen Einheiten.")]
    public async Task<List<MerkmalMitWerten>> MerkmaleDerFamilie(int familieId, CancellationToken ct)
    {
        var ergebnis = new List<MerkmalMitWerten>();
        foreach (var m in await merkmale.MerkmaleDerFamilieAsync(familieId, ct))
        {
            var werte = m.KatalogId is { } katalogId ? await merkmale.SichtbareWerteAsync(katalogId, ct) : [];
            var einheiten = await db.Einheiten.Where(x => x.KatalogId == m.EinheitKatalogId).OrderBy(x => x.Faktor)
                .Select(x => new EinheitDto(x.Id, x.Bezeichnung, x.Faktor)).ToListAsync(ct);
            ergebnis.Add(new(m.Id, m.Bezeichnung, m.Typ, einheiten, m.StandardEinheitId, [.. werte.Select(w => new KatalogwertDto(w.Id, w.Wert))]));
        }
        return ergebnis;
    }

    [McpServerTool(Name = "lagerorte_suchen", ReadOnly = true)]
    [Description("Sucht aktive Lagerorte nach Bezeichnung, höchstens 100 Treffer.")]
    public Task<List<StammDto>> LagerorteSuchen(string text, CancellationToken ct)
    {
        var muster = TeileDienst.Suchmuster(text);
        return db.Lagerorte.Aktive().Where(l => EF.Functions.ILike(l.Bezeichnung, muster, "\\"))
            .OrderBy(l => l.Bezeichnung).Take(100).Select(l => new StammDto(l.Id, l.Bezeichnung, l.AktivKz)).ToListAsync(ct);
    }

    [McpServerTool(Name = "stuecklisten_auflisten", ReadOnly = true)]
    [Description("Alle aktiven Stücklisten.")]
    public Task<List<StuecklisteDto>> StuecklistenAuflisten(CancellationToken ct) =>
        db.Stuecklisten.Aktive().OrderBy(s => s.Bezeichnung).Select(s => new StuecklisteDto(s.Id, s.Bezeichnung, s.Beschreibung, s.AktivKz)).ToListAsync(ct);

    [McpServerTool(Name = "stueckliste_verfuegbarkeit", ReadOnly = true)]
    [Description("Prüft, ob der Bestand für eine Anzahl Reparaturen nach dieser Stückliste reicht.")]
    public Task<List<Verfuegbarkeit>> StuecklisteVerfuegbarkeit(int stuecklisteId, CancellationToken ct, int anzahl = 1) =>
        AusfuehrenAsync(async () => await teile.VerfuegbarkeitAsync(stuecklisteId, anzahl, ct)
            ?? throw new McpException($"Stückliste {stuecklisteId} ist nicht vorhanden."));

    [McpServerTool(Name = "buchen", Destructive = false, Idempotent = false)]
    [Description("Bucht einen Zugang oder Abgang. Der Bestand am Lagerort darf nicht negativ werden.")]
    public Task<NeueId> Buchen(int teilId, int lagerortId, Buchungsart buchungsart, decimal menge,
        [Description("Name der Person, für die gebucht wird")] string benutzer, CancellationToken ct, string? bemerkung = null) =>
        AusfuehrenAsync(async () => new NeueId(await buchungen.BuchenAsync(teilId, lagerortId, buchungsart, menge, benutzer, bemerkung, ct)));

    [McpServerTool(Name = "umbuchen", Destructive = false, Idempotent = false)]
    [Description("Bucht eine Menge von einem Lagerort auf einen anderen.")]
    public Task<string> Umbuchen(int teilId, int vonLagerortId, int nachLagerortId, decimal menge,
        [Description("Name der Person, für die gebucht wird")] string benutzer, CancellationToken ct, string? bemerkung = null) =>
        AusfuehrenAsync(async () =>
        {
            await buchungen.UmbuchenAsync(teilId, vonLagerortId, nachLagerortId, menge, benutzer, bemerkung, ct);
            return "Umgebucht.";
        });

    /// <summary>Nur McpException-Meldungen erreichen den Client, deshalb werden fachliche Fehler übersetzt.</summary>
    private static async Task<T> AusfuehrenAsync<T>(Func<Task<T>> aktion)
    {
        try
        {
            return await aktion();
        }
        catch (Exception e) when (FehlerBehandlung.Meldung(e) is { } meldung)
        {
            throw new McpException(meldung);
        }
    }
}
