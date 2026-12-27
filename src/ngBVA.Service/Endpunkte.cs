using Microsoft.EntityFrameworkCore;
using ngBVA.Daten;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Service;

public static class Endpunkte
{
    public static void MapTeileverwaltung(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        Teile(api.MapGroup("/teile").WithTags("Teile"));
        Familien(api.MapGroup("/familien").WithTags("Familien"));
        Merkmale(api.MapGroup("/merkmale").WithTags("Merkmale"));
        Kataloge(api.MapGroup("/kataloge").WithTags("Kataloge"));
        Lagerorte(api.MapGroup("/lagerorte").WithTags("Lagerorte"));
        Buchungen(api.MapGroup("/buchungen").WithTags("Buchungen"));
        Stuecklisten(api.MapGroup("/stuecklisten").WithTags("Stücklisten"));
        Lieferanten(api.MapGroup("/lieferanten").WithTags("Lieferanten"));
    }

    private static void Teile(RouteGroupBuilder g)
    {
        // POST, weil die Merkmal-Filter eine Struktur haben, die nicht in eine Query passt.
        g.MapPost("/suche", (TeileSuche suche, TeileDienst dienst, CancellationToken ct) => dienst.SuchenAsync(suche, ct));
        g.MapGet("/{id:int}", async (int id, TeileDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.DetailAsync(id, ct)));

        g.MapPost("", (TeilEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db, new TeiTeil
        {
            Bezeichnung = Bezeichnung(e.Bezeichnung), Beschreibung = e.Beschreibung, FamilieId = e.FamilieId,
            MinBestand = e.MinBestand, MaxBestand = e.MaxBestand, AktivKz = e.AktivKz ?? true,
        }, ct));
        g.MapPut("/{id:int}", (int id, TeilEingabe e, BvaDbContext db, CancellationToken ct) => AendernAsync<TeiTeil>(db, id, e.AktivKz, t =>
        {
            (t.Bezeichnung, t.Beschreibung, t.FamilieId) = (Bezeichnung(e.Bezeichnung), e.Beschreibung, e.FamilieId);
            (t.MinBestand, t.MaxBestand) = (e.MinBestand, e.MaxBestand);
        }, ct));

        g.MapPut("/{id:int}/merkmale/{merkmalId:int}", async (int id, int merkmalId, MerkmalwertEingabe e, MerkmalDienst dienst, CancellationToken ct) =>
        {
            await dienst.WertSetzenAsync(id, merkmalId, e.Zahl, e.Text, e.MerkmalWertId, ct);
            return Results.NoContent();
        });
        g.MapDelete("/{id:int}/merkmale/{merkmalId:int}", (int id, int merkmalId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.TeilMerkmale.Where(m => m.TeilId == id && m.MerkmalId == merkmalId), ct));

        g.MapPost("/{id:int}/lieferanten", async (int id, LieferantTeilEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            var eintrag = new TeiLieferantTeil { TeilId = id, LieferantId = e.LieferantId, Artikelnummer = e.Artikelnummer, Einzelpreis = e.Einzelpreis };
            db.Add(eintrag);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new NeueId(eintrag.Id));
        });
        g.MapDelete("/{id:int}/lieferanten/{lieferantTeilId:int}", (int id, int lieferantTeilId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.LieferantTeile.Where(l => l.TeilId == id && l.Id == lieferantTeilId), ct));
    }

    private static void Familien(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) => db.Familien
            .Where(f => auchInaktive || f.AktivKz).OrderBy(f => f.Bezeichnung)
            .Select(f => new FamilieDto(f.Id, f.Bezeichnung, f.ParentId, f.AktivKz)).ToListAsync(ct));
        g.MapPost("", (FamilieEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiFamilie { Bezeichnung = Bezeichnung(e.Bezeichnung), ParentId = e.ParentId, AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", async (int id, FamilieEingabe e, BvaDbContext db, FamilieDienst dienst, CancellationToken ct) =>
        {
            await dienst.ParentPruefenAsync(id, e.ParentId, ct);
            return await AendernAsync<TeiFamilie>(db, id, e.AktivKz, f => (f.Bezeichnung, f.ParentId) = (Bezeichnung(e.Bezeichnung), e.ParentId), ct);
        });

        g.MapGet("/{id:int}/merkmale", async (int id, MerkmalDienst dienst, CancellationToken ct) =>
            (await dienst.MerkmaleDerFamilieAsync(id, ct)).Select(MerkmalDto)).WithSummary("Merkmale einschließlich der geerbten");
        g.MapPut("/{id:int}/merkmale/{merkmalId:int}", async (int id, int merkmalId, BvaDbContext db, CancellationToken ct) =>
        {
            if (await db.FamilieMerkmale.FindAsync([id, merkmalId], ct) is null)
            {
                db.Add(new TeiFamilieMerkmal { FamilieId = id, MerkmalId = merkmalId });
                await db.SaveChangesAsync(ct);
            }
            return Results.NoContent();
        });
        g.MapDelete("/{id:int}/merkmale/{merkmalId:int}", (int id, int merkmalId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.FamilieMerkmale.Where(m => m.FamilieId == id && m.MerkmalId == merkmalId), ct));
    }

    private static void Merkmale(RouteGroupBuilder g)
    {
        g.MapGet("", async (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) =>
            (await db.Merkmale.Where(m => auchInaktive || m.AktivKz).OrderBy(m => m.Bezeichnung).ToListAsync(ct)).Select(MerkmalDto));
        g.MapPost("", (MerkmalNeu e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiMerkmal { Bezeichnung = Bezeichnung(e.Bezeichnung), Typ = e.Typ, Einheit = e.Einheit, KatalogId = e.KatalogId }, ct));
        g.MapPut("/{id:int}", (int id, MerkmalAenderung e, BvaDbContext db, CancellationToken ct) => AendernAsync<TeiMerkmal>(db, id, e.AktivKz,
            m => (m.Bezeichnung, m.Einheit) = (Bezeichnung(e.Bezeichnung), e.Einheit), ct));
    }

    private static void Kataloge(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) => db.MerkmalKataloge
            .Where(k => auchInaktive || k.AktivKz).OrderBy(k => k.Bezeichnung)
            .Select(k => new StammDto(k.Id, k.Bezeichnung, k.AktivKz)).ToListAsync(ct));
        g.MapPost("", (StammEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiMerkmalKatalog { Bezeichnung = Bezeichnung(e.Bezeichnung), AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, StammEingabe e, BvaDbContext db, CancellationToken ct) =>
            AendernAsync<TeiMerkmalKatalog>(db, id, e.AktivKz, k => k.Bezeichnung = Bezeichnung(e.Bezeichnung), ct));

        g.MapGet("/{id:int}/werte", async (int id, MerkmalDienst dienst, CancellationToken ct) =>
            (await dienst.SichtbareWerteAsync(id, ct)).Select(w => new KatalogwertDto(w.Id, w.Wert)));
        g.MapPost("/{id:int}/werte", async (int id, KatalogwertEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            var wert = new TeiMerkmalWert { KatalogId = id, Wert = Pflichtfeld.Pruefen(e.Wert, "Wert") };
            db.Add(wert);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new NeueId(wert.Id));
        });
    }

    private static void Lagerorte(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, string? suche = null, bool auchInaktive = false) =>
        {
            var muster = TeileDienst.Suchmuster(suche ?? "");
            return db.Lagerorte.Where(l => (auchInaktive || l.AktivKz) && EF.Functions.ILike(l.Bezeichnung, muster, "\\"))
                .OrderBy(l => l.Bezeichnung).Select(l => new StammDto(l.Id, l.Bezeichnung, l.AktivKz)).ToListAsync(ct);
        });
        g.MapPost("", (StammEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiLagerort { Bezeichnung = Bezeichnung(e.Bezeichnung), AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, StammEingabe e, BvaDbContext db, CancellationToken ct) =>
            AendernAsync<TeiLagerort>(db, id, e.AktivKz, l => l.Bezeichnung = Bezeichnung(e.Bezeichnung), ct));
    }

    private static void Buchungen(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, int? teilId = null, int? lagerortId = null, int anzahl = 100) => db.Buchungen
            .Where(b => (teilId == null || b.TeilId == teilId) && (lagerortId == null || b.LagerortId == lagerortId))
            .OrderByDescending(b => b.Zeitpunkt).ThenByDescending(b => b.Id).Take(Math.Clamp(anzahl, 1, 1000))
            .Select(b => new BuchungDto(b.Id, b.TeilId, b.Teil.Bezeichnung, b.LagerortId, b.Lagerort.Bezeichnung,
                b.Buchungsart, b.Menge, b.Zeitpunkt, b.Benutzer, b.Bemerkung))
            .ToListAsync(ct)).WithSummary("Neueste Buchungen zuerst");
        g.MapPost("", async (BuchungEingabe e, BuchungDienst dienst, CancellationToken ct) => Results.Created((string?)null,
            new NeueId(await dienst.BuchenAsync(e.TeilId, e.LagerortId, e.Buchungsart, e.Menge, e.Benutzer, e.Bemerkung, ct))));
        g.MapPost("/umbuchung", async (UmbuchungEingabe e, BuchungDienst dienst, CancellationToken ct) =>
        {
            await dienst.UmbuchenAsync(e.TeilId, e.VonLagerortId, e.NachLagerortId, e.Menge, e.Benutzer, e.Bemerkung, ct);
            return Results.NoContent();
        });
        g.MapDelete("/{id:int}", async (int id, BuchungDienst dienst, CancellationToken ct) =>
            await dienst.LoeschenAsync(id, ct) ? Results.NoContent() : Results.NotFound());
    }

    private static void Stuecklisten(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) => db.Stuecklisten
            .Where(s => auchInaktive || s.AktivKz).OrderBy(s => s.Bezeichnung)
            .Select(s => new StuecklisteDto(s.Id, s.Bezeichnung, s.Beschreibung, s.AktivKz)).ToListAsync(ct));
        g.MapPost("", (StuecklisteEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiStueckliste { Bezeichnung = Bezeichnung(e.Bezeichnung), Beschreibung = e.Beschreibung, AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, StuecklisteEingabe e, BvaDbContext db, CancellationToken ct) => AendernAsync<TeiStueckliste>(db, id, e.AktivKz,
            s => (s.Bezeichnung, s.Beschreibung) = (Bezeichnung(e.Bezeichnung), e.Beschreibung), ct));

        g.MapGet("/{id:int}/positionen", (int id, BvaDbContext db, CancellationToken ct) => db.StuecklistePositionen
            .Where(p => p.StuecklisteId == id).OrderBy(p => p.Position)
            .Select(p => new PositionDto(p.Id, p.TeilId, p.Teil.Bezeichnung, p.Menge, p.Position)).ToListAsync(ct));
        g.MapPost("/{id:int}/positionen", async (int id, PositionEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            if (e.Menge <= 0)
                throw new RegelverletzungException("Die Menge muss größer als 0 sein.");
            var pos = new TeiStuecklistePos { StuecklisteId = id, TeilId = e.TeilId, Menge = e.Menge, Position = e.Position };
            db.Add(pos);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new NeueId(pos.Id));
        });
        g.MapDelete("/{id:int}/positionen/{posId:int}", (int id, int posId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.StuecklistePositionen.Where(p => p.StuecklisteId == id && p.Id == posId), ct));
        g.MapGet("/{id:int}/verfuegbarkeit", async (int id, TeileDienst dienst, CancellationToken ct, int anzahl = 1) =>
            OderNichtGefunden(await dienst.VerfuegbarkeitAsync(id, anzahl, ct)));
    }

    private static void Lieferanten(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) => db.Lieferanten
            .Where(l => auchInaktive || l.AktivKz).OrderBy(l => l.Name)
            .Select(l => new LieferantDto(l.Id, l.Name, l.Kontaktdaten, l.AktivKz)).ToListAsync(ct));
        g.MapPost("", (LieferantEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiLieferant { Name = Pflichtfeld.Pruefen(e.Name, "Name"), Kontaktdaten = e.Kontaktdaten, AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, LieferantEingabe e, BvaDbContext db, CancellationToken ct) => AendernAsync<TeiLieferant>(db, id, e.AktivKz,
            l => (l.Name, l.Kontaktdaten) = (Pflichtfeld.Pruefen(e.Name, "Name"), e.Kontaktdaten), ct));
    }

    private static string Bezeichnung(string? wert) => Pflichtfeld.Pruefen(wert, "Bezeichnung");

    private static MerkmalDto MerkmalDto(TeiMerkmal m) => new(m.Id, m.Bezeichnung, m.Typ, m.Einheit, m.KatalogId, m.AktivKz);

    private static IResult OderNichtGefunden<T>(T? wert) => wert is null ? Results.NotFound() : Results.Ok(wert);

    private static async Task<IResult> AnlegenAsync<T>(BvaDbContext db, T satz, CancellationToken ct) where T : class, IStammdatum
    {
        db.Add(satz);
        await db.SaveChangesAsync(ct);
        return Results.Created((string?)null, new NeueId(satz.Id));
    }

    private static async Task<IResult> AendernAsync<T>(BvaDbContext db, int id, bool? aktivKz, Action<T> aendern, CancellationToken ct)
        where T : class, IStammdatum
    {
        if (await db.Set<T>().FindAsync([id], ct) is not { } satz)
            return Results.NotFound();
        aendern(satz);
        satz.AktivKz = aktivKz ?? satz.AktivKz;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>Nur für abhängige Entitäten. Stammdaten werden deaktiviert, Buchungen löscht der BuchungDienst.</summary>
    private static async Task<IResult> LoeschenAsync<T>(IQueryable<T> abfrage, CancellationToken ct) where T : class =>
        await abfrage.ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound();
}
