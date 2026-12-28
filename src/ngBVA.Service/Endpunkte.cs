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
        EinheitKataloge(api.MapGroup("/einheitkataloge").WithTags("Einheiten-Kataloge"));
        Lagerorte(api.MapGroup("/lagerorte").WithTags("Lagerorte"));
        Buchungen(api.MapGroup("/buchungen").WithTags("Buchungen"));
        Stuecklisten(api.MapGroup("/stuecklisten").WithTags("Stücklisten"));
        Lieferanten(api.MapGroup("/lieferanten").WithTags("Lieferanten"));
        Dokumente(api.MapGroup("/dokumente").WithTags("Dokumente"));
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
            await dienst.WertSetzenAsync(id, merkmalId, e.Zahl, e.Text, e.MerkmalWertId, e.EinheitId, ct);
            return Results.NoContent();
        });
        g.MapDelete("/{id:int}/merkmale/{merkmalId:int}", (int id, int merkmalId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.TeilMerkmale.Where(m => m.TeilId == id && m.MerkmalId == merkmalId), ct));

        g.MapPost("/{id:int}/dokumente", async (int id, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            Results.Created((string?)null, new NeueId(await dienst.AnlegenAsync(id, name, art, anfrage.Body, benutzer, ct))))
            .WithSummary("Die Datei steht unverändert im Anfragetext");

        g.MapPost("/{id:int}/lieferanten", async (int id, LieferantTeilEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            var eintrag = new TeiLieferantTeil { TeilId = id, LieferantId = e.LieferantId, Artikelnummer = e.Artikelnummer, Einzelpreis = e.Einzelpreis };
            db.Add(eintrag);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new NeueId(eintrag.Id));
        });
        g.MapPut("/{id:int}/lieferanten/{lieferantTeilId:int}", async (int id, int lieferantTeilId, LieferantTeilEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            var eintrag = await db.LieferantTeile.SingleOrDefaultAsync(l => l.TeilId == id && l.Id == lieferantTeilId, ct);
            if (eintrag is null)
                return Results.NotFound();
            (eintrag.LieferantId, eintrag.Artikelnummer, eintrag.Einzelpreis) = (e.LieferantId, e.Artikelnummer, e.Einzelpreis);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        g.MapDelete("/{id:int}/lieferanten/{lieferantTeilId:int}", (int id, int lieferantTeilId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.LieferantTeile.Where(l => l.TeilId == id && l.Id == lieferantTeilId), ct));
    }

    private static void Dokumente(RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}", async (int id, DokumentDienst dienst, CancellationToken ct) =>
            await dienst.DateiAsync(id, ct) is { } d ? Results.File(d.Datei, d.Typ, d.Name) : Results.NotFound());
        g.MapPut("/{id:int}", async (int id, DokumentAenderung e, DokumentDienst dienst, CancellationToken ct) =>
            await dienst.UmbenennenAsync(id, e.Name, ct) ? Results.NoContent() : Results.NotFound());
        g.MapDelete("/{id:int}", async (int id, DokumentDienst dienst, CancellationToken ct) =>
            await dienst.DeaktivierenAsync(id, ct) ? Results.NoContent() : Results.NotFound());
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

        g.MapGet("/{id:int}/merkmale", async (int id, MerkmalDienst dienst, CancellationToken ct, bool nurEigene = false) =>
            (await dienst.MerkmaleDerFamilieAsync(id, ct, nurEigene)).Select(MerkmalDto)).WithSummary("Merkmale einschließlich der geerbten");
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
        g.MapPost("", async (MerkmalNeu e, BvaDbContext db, CancellationToken ct) =>
        {
            await StandardEinheitPruefenAsync(db, e.StandardEinheitId, e.EinheitKatalogId, ct);
            return await AnlegenAsync(db, new TeiMerkmal
            {
                Bezeichnung = Bezeichnung(e.Bezeichnung), Typ = e.Typ, KatalogId = e.KatalogId,
                EinheitKatalogId = e.EinheitKatalogId, StandardEinheitId = e.StandardEinheitId,
            }, ct);
        });
        g.MapPut("/{id:int}", async (int id, MerkmalAenderung e, BvaDbContext db, CancellationToken ct) =>
        {
            if (await db.TeilMerkmale.AnyAsync(t => t.MerkmalId == id && t.Merkmal.EinheitKatalogId != e.EinheitKatalogId, ct))
                throw new RegelverletzungException("Der Einheiten-Katalog kann nicht mehr geändert werden, weil Teile bereits Werte haben.");
            await StandardEinheitPruefenAsync(db, e.StandardEinheitId, e.EinheitKatalogId, ct);
            return await AendernAsync<TeiMerkmal>(db, id, e.AktivKz, m =>
                (m.Bezeichnung, m.EinheitKatalogId, m.StandardEinheitId) = (Bezeichnung(e.Bezeichnung), e.EinheitKatalogId, e.StandardEinheitId), ct);
        });
    }

    private static async Task StandardEinheitPruefenAsync(BvaDbContext db, int? einheitId, int? katalogId, CancellationToken ct)
    {
        if (einheitId is not null && !await db.Einheiten.AnyAsync(x => x.Id == einheitId && x.KatalogId == katalogId, ct))
            throw new RegelverletzungException("Die Standardeinheit muss aus dem Einheiten-Katalog des Merkmals stammen.");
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

    private static void EinheitKataloge(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, bool auchInaktive = false) => db.EinheitKataloge
            .Where(k => auchInaktive || k.AktivKz).OrderBy(k => k.Bezeichnung)
            .Select(k => new StammDto(k.Id, k.Bezeichnung, k.AktivKz)).ToListAsync(ct));
        g.MapPost("", (StammEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiEinheitKatalog { Bezeichnung = Bezeichnung(e.Bezeichnung), AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, StammEingabe e, BvaDbContext db, CancellationToken ct) =>
            AendernAsync<TeiEinheitKatalog>(db, id, e.AktivKz, k => k.Bezeichnung = Bezeichnung(e.Bezeichnung), ct));

        g.MapGet("/{id:int}/einheiten", (int id, BvaDbContext db, CancellationToken ct) => db.Einheiten
            .Where(x => x.KatalogId == id).OrderBy(x => x.Faktor)
            .Select(x => new EinheitDto(x.Id, x.Bezeichnung, x.Faktor)).ToListAsync(ct));
        g.MapPost("/{id:int}/einheiten", async (int id, EinheitEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            if (e.Faktor <= 0)
                throw new RegelverletzungException("Der Faktor muss größer als 0 sein.");
            var einheit = new TeiEinheit { KatalogId = id, Bezeichnung = Bezeichnung(e.Bezeichnung), Faktor = e.Faktor };
            db.Add(einheit);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new NeueId(einheit.Id));
        });
        g.MapDelete("/{id:int}/einheiten/{einheitId:int}", async (int id, int einheitId, BvaDbContext db, CancellationToken ct) =>
        {
            if (await db.Merkmale.AnyAsync(m => m.StandardEinheitId == einheitId, ct))
                throw new RegelverletzungException("Die Einheit ist Standardeinheit eines Merkmals und kann nicht gelöscht werden.");
            if (await db.TeilMerkmale.AnyAsync(t => t.EinheitId == einheitId, ct))
                throw new RegelverletzungException("Die Einheit wird bei Teilen verwendet und kann nicht gelöscht werden.");
            return await LoeschenAsync(db.Einheiten.Where(x => x.KatalogId == id && x.Id == einheitId), ct);
        });
    }

    private static void Lagerorte(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, string? suche = null, bool auchInaktive = false, bool nurLeere = false) =>
        {
            var muster = TeileDienst.Suchmuster(suche ?? "");
            // Leer heißt: keine Buchung oder über alle Teile ein Bestand von 0.
            return db.Lagerorte.Where(l => (auchInaktive || l.AktivKz) && EF.Functions.ILike(l.Bezeichnung, muster, "\\"))
                .Where(l => !nurLeere || db.Buchungen.Where(b => b.LagerortId == l.Id).Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge) == 0)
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
        g.MapPut("/{id:int}/positionen/{posId:int}", async (int id, int posId, PositionEingabe e, BvaDbContext db, CancellationToken ct) =>
        {
            if (e.Menge <= 0)
                throw new RegelverletzungException("Die Menge muss größer als 0 sein.");
            var pos = await db.StuecklistePositionen.SingleOrDefaultAsync(p => p.StuecklisteId == id && p.Id == posId, ct);
            if (pos is null)
                return Results.NotFound();
            (pos.TeilId, pos.Menge, pos.Position) = (e.TeilId, e.Menge, e.Position);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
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

    private static MerkmalDto MerkmalDto(TeiMerkmal m) => new(m.Id, m.Bezeichnung, m.Typ, m.EinheitKatalogId, m.KatalogId, m.AktivKz, m.StandardEinheitId);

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

    /// <summary>Nur für abhängige Entitäten. Stammdaten werden deaktiviert, Buchungen bleiben immer erhalten.</summary>
    private static async Task<IResult> LoeschenAsync<T>(IQueryable<T> abfrage, CancellationToken ct) where T : class =>
        await abfrage.ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound();
}
