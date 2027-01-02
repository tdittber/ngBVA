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
        StuecklisteKategorien(api.MapGroup("/stuecklistenkategorien").WithTags("Stücklisten-Kategorien"));
        Lieferanten(api.MapGroup("/lieferanten").WithTags("Lieferanten"));
        LeistungKategorien(api.MapGroup("/leistungskategorien").WithTags("Leistungs-Kategorien"));
        Leistungen(api.MapGroup("/leistungen").WithTags("Leistungen"));
        Kunden(api.MapGroup("/kunden").WithTags("Kunden"));
        Auftraege(api.MapGroup("/auftraege").WithTags("Aufträge"));
        Lebenslaeufe(api.MapGroup("/lebenslaeufe").WithTags("Lebensläufe"));
        Pruefplaene(api.MapGroup("/pruefplaene").WithTags("Prüfpläne"));
        Dokumente(api.MapGroup("/dokumente").WithTags("Dokumente"));
        Drucklayouts(api.MapGroup("/drucklayouts").WithTags("Drucklayouts"));
        Druck(api.MapGroup("/druck").WithTags("Druck"));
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
        g.MapPut("/{id:int}", async (int id, DokumentAenderung e, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            await dienst.UmbenennenAsync(id, e.Name, benutzer, ct) ? Results.NoContent() : Results.NotFound());
        g.MapDelete("/{id:int}", async (int id, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            await dienst.DeaktivierenAsync(id, benutzer, ct) ? Results.NoContent() : Results.NotFound());
    }

    private static void Drucklayouts(RouteGroupBuilder g)
    {
        g.MapGet("", (DrucklayoutDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.AlleAsync(auchInaktive, ct));
        g.MapPost("", async (DrucklayoutEingabe e, DrucklayoutDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.SpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, DrucklayoutEingabe e, DrucklayoutDienst dienst, CancellationToken ct) =>
            await dienst.SpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());
        g.MapPost("/{id:int}/logo", async (int id, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct) =>
            await dienst.LogoSetzenAsync(id, anfrage.Body, ct) ? Results.NoContent() : Results.NotFound())
            .WithSummary("Die Datei steht unverändert im Anfragetext");
        g.MapDelete("/{id:int}/logo", async (int id, DokumentDienst dienst, CancellationToken ct) =>
            await dienst.LogoEntfernenAsync(id, ct) ? Results.NoContent() : Results.NotFound());
    }

    private static void Druck(RouteGroupBuilder g)
    {
        g.MapGet("/stuecklisten/{id:int}", async (int id, DruckDienst dienst, CancellationToken ct) => AlsDatei(await dienst.StuecklisteAsync(id, ct)))
            .WithSummary("Stückliste als PDF");
        g.MapGet("/preisliste", async (DruckDienst dienst, CancellationToken ct, int? kategorieId = null) => AlsDatei(await dienst.PreislisteAsync(kategorieId, ct)))
            .WithSummary("Preisliste als PDF, mit den Leistungen aller untergeordneten Kategorien");
        g.MapGet("/drucklayouts/{id:int}", async (int id, DruckDienst dienst, CancellationToken ct) => AlsDatei(await dienst.VorschauAsync(id, ct)))
            .WithSummary("Vorschau eines Drucklayouts als PDF");
        g.MapGet("/codes", async (DruckDienst dienst, CancellationToken ct, int[] ids, int? auftragId = null) => AlsDatei(await dienst.CodesAsync(auftragId, ids, ct)))
            .WithSummary("Codes eines Auftrags oder einzelner Lebensläufe als PDF");

        static IResult AlsDatei(DruckDienst.Pdf? pdf) => pdf is null ? Results.NotFound() : Results.File(pdf.Inhalt, "application/pdf", pdf.Name);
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
            (await dienst.MerkmaleDerFamilieAsync(id, ct, nurEigene)).Select(MerkmalDto)).WithSummary("Eigene Merkmale in ihrer Reihenfolge, danach die geerbten");
        g.MapPut("/{id:int}/merkmale", async (int id, int[] merkmalIds, MerkmalDienst dienst, CancellationToken ct) =>
        {
            await dienst.ZuordnungenSetzenAsync(id, merkmalIds, ct);
            return Results.NoContent();
        }).WithSummary("Ersetzt die eigenen Merkmale, die Reihenfolge der Ids wird übernommen");
        g.MapPut("/{id:int}/merkmale/{merkmalId:int}", async (int id, int merkmalId, MerkmalDienst dienst, CancellationToken ct) =>
        {
            await dienst.ZuordnenAsync(id, merkmalId, ct);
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

        g.MapGet("/einheiten", (BvaDbContext db, CancellationToken ct) => db.Einheiten
            .Where(x => x.Katalog.AktivKz).OrderBy(x => x.Katalog.Bezeichnung).ThenBy(x => x.Faktor)
            .Select(x => new EinheitAuswahl(x.Id, x.Bezeichnung, x.Katalog.Bezeichnung)).ToListAsync(ct))
            .WithSummary("Einheiten aller aktiven Kataloge");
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
            if (await db.Pruefschritte.AnyAsync(s => s.EinheitId == einheitId, ct))
                throw new RegelverletzungException("Die Einheit wird in einem Prüfschritt verwendet und kann nicht gelöscht werden.");
            return await LoeschenAsync(db.Einheiten.Where(x => x.KatalogId == id && x.Id == einheitId), ct);
        });
    }

    private static void Lagerorte(RouteGroupBuilder g)
    {
        g.MapGet("", (BvaDbContext db, CancellationToken ct, string? suche = null, bool auchInaktive = false, bool nurLeere = false) =>
        {
            var muster = TeileDienst.Suchmuster(suche ?? "");
            // Leer heißt: kein Teil hat hier Bestand.
            return db.Lagerorte.Where(l => (auchInaktive || l.AktivKz) && EF.Functions.ILike(l.Bezeichnung, muster, "\\"))
                .Select(l => new { Ort = l, Teile = db.Buchungen.Where(b => b.LagerortId == l.Id).GroupBy(b => b.TeilId)
                    .Count(g => g.Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge) != 0) })
                .Where(x => !nurLeere || x.Teile == 0)
                .OrderBy(x => x.Ort.Bezeichnung).Select(x => new LagerortDto(x.Ort.Id, x.Ort.Bezeichnung, x.Ort.AktivKz, x.Teile,
                    x.Ort.LetzteBuchungAm, x.Ort.LetztesTeil!.Bezeichnung)).ToListAsync(ct);
        });
        g.MapGet("/{id:int}/teile", async (int id, TeileDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.AmLagerortAsync(id, ct)))
            .WithSummary("Teile mit Bestand an diesem Lagerort");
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
            .Select(BuchungDienst.AlsDto).ToListAsync(ct)).WithSummary("Neueste Buchungen zuerst");
        g.MapPost("/suche", (BuchungSuche suche, BuchungDienst dienst, CancellationToken ct) => dienst.SuchenAsync(suche, ct))
            .WithSummary("Buchungs-Historie seitenweise mit Filter und Sortierung");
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
        g.MapGet("", (StuecklisteDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.ListenAsync(auchInaktive, ct));
        g.MapPost("", (StuecklisteEingabe e, BvaDbContext db, CancellationToken ct) => AnlegenAsync(db,
            new TeiStueckliste { Bezeichnung = Bezeichnung(e.Bezeichnung), Beschreibung = e.Beschreibung, KategorieId = e.KategorieId, AktivKz = e.AktivKz ?? true }, ct));
        g.MapPut("/{id:int}", (int id, StuecklisteEingabe e, BvaDbContext db, CancellationToken ct) => AendernAsync<TeiStueckliste>(db, id, e.AktivKz,
            s => (s.Bezeichnung, s.Beschreibung, s.KategorieId) = (Bezeichnung(e.Bezeichnung), e.Beschreibung, e.KategorieId), ct));

        g.MapGet("/{id:int}/positionen", (int id, BvaDbContext db, CancellationToken ct) => db.StuecklistePositionen
            .Where(p => p.StuecklisteId == id).OrderBy(p => p.Position)
            .Select(p => new PositionDto(p.Id, p.TeilId, p.Teil.Bezeichnung, p.Menge, p.Position, p.Variante, p.Teil.Beschreibung)).ToListAsync(ct));
        g.MapPost("/{id:int}/positionen", async (int id, PositionEingabe e, StuecklisteDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.PositionSpeichernAsync(id, null, e, ct))!.Value)));
        g.MapPut("/{id:int}/positionen/{posId:int}", async (int id, int posId, PositionEingabe e, StuecklisteDienst dienst, CancellationToken ct) =>
            await dienst.PositionSpeichernAsync(id, posId, e, ct) is null ? Results.NotFound() : Results.NoContent());
        g.MapDelete("/{id:int}/positionen/{posId:int}", (int id, int posId, BvaDbContext db, CancellationToken ct) =>
            LoeschenAsync(db.StuecklistePositionen.Where(p => p.StuecklisteId == id && p.Id == posId), ct));
        g.MapGet("/{id:int}/verfuegbarkeit", async (int id, StuecklisteDienst dienst, CancellationToken ct, int anzahl = 1, string? variante = null) =>
            OderNichtGefunden(await dienst.VerfuegbarkeitAsync(id, anzahl, variante, ct))).WithSummary("Bedarf ohne Variante, auf Wunsch zusätzlich mit den Teilen einer Variante");
        g.MapPost("/{id:int}/ausbuchung", async (int id, AusbuchungEingabe e, StuecklisteDienst dienst, CancellationToken ct) =>
        {
            await dienst.AusbuchenAsync(id, e, ct);
            return Results.NoContent();
        }).WithSummary("Bucht den ganzen Bedarf ab oder nichts");
    }

    private static void StuecklisteKategorien(RouteGroupBuilder g)
    {
        g.MapGet("", (StuecklisteDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.KategorienAsync(auchInaktive, ct));
        g.MapPost("", async (StuecklisteKategorieEingabe e, StuecklisteDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.KategorieSpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, StuecklisteKategorieEingabe e, StuecklisteDienst dienst, CancellationToken ct) =>
            await dienst.KategorieSpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());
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

    private static void LeistungKategorien(RouteGroupBuilder g)
    {
        g.MapGet("", (LeistungDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.KategorienAsync(auchInaktive, ct));
        g.MapPost("", async (LeistungKategorieEingabe e, LeistungDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.KategorieSpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, LeistungKategorieEingabe e, LeistungDienst dienst, CancellationToken ct) =>
            await dienst.KategorieSpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());
    }

    private static void Leistungen(RouteGroupBuilder g)
    {
        g.MapGet("", (LeistungDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.LeistungenAsync(auchInaktive, ct));
        g.MapPost("", async (LeistungEingabe e, LeistungDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.LeistungSpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, LeistungEingabe e, LeistungDienst dienst, CancellationToken ct) =>
            await dienst.LeistungSpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());
    }

    private static void Kunden(RouteGroupBuilder g)
    {
        g.MapGet("", (KundeDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.AlleAsync(auchInaktive, ct));
        g.MapPost("", async (KundeEingabe e, KundeDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.SpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, KundeEingabe e, KundeDienst dienst, CancellationToken ct) =>
            await dienst.SpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());
    }

    private static void Auftraege(RouteGroupBuilder g)
    {
        g.MapGet("", (AuftragDienst dienst, CancellationToken ct) => dienst.AlleAsync(ct));
        g.MapGet("/{id:int}", async (int id, AuftragDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.DetailAsync(id, ct)))
            .WithSummary("Positionen und Dokumente eines Auftrags");
        g.MapPost("", async (AuftragEingabe e, AuftragDienst dienst, CancellationToken ct) =>
            Results.Created((string?)null, new NeueId((await dienst.SpeichernAsync(null, e, ct))!.Value)));
        g.MapPut("/{id:int}", async (int id, AuftragEingabe e, AuftragDienst dienst, CancellationToken ct) =>
            await dienst.SpeichernAsync(id, e, ct) is null ? Results.NotFound() : Results.NoContent());

        g.MapPost("/{id:int}/positionen", async (int id, AuftragPosEingabe e, AuftragDienst dienst, CancellationToken ct) =>
            await dienst.PositionSpeichernAsync(id, null, e, ct) is { } neu ? Results.Created((string?)null, new NeueId(neu)) : Results.NotFound());
        g.MapPut("/{id:int}/positionen/{posId:int}", async (int id, int posId, AuftragPosEingabe e, AuftragDienst dienst, CancellationToken ct) =>
            await dienst.PositionSpeichernAsync(id, posId, e, ct) is null ? Results.NotFound() : Results.NoContent());
        g.MapDelete("/{id:int}/positionen/{posId:int}", async (int id, int posId, AuftragDienst dienst, CancellationToken ct) =>
            await dienst.PositionEntfernenAsync(id, posId, ct) ? Results.NoContent() : Results.NotFound());
        g.MapGet("/{id:int}/verfuegbarkeit", async (int id, AuftragDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.BedarfAsync(id, ct)))
            .WithSummary("Bedarf der noch nicht erledigten Positionen gegen den Bestand, nur immer benötigte Teile");
        g.MapPost("/{id:int}/dokumente", async (int id, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            Results.Created((string?)null, new NeueId(await dienst.FuerAuftragAnlegenAsync(id, name, art, anfrage.Body, benutzer, ct))))
            .WithSummary("Die Datei steht unverändert im Anfragetext");
        g.MapPost("/{id:int}/eingang", async (int id, EingangEingabe e, LebenslaufDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.EingangAsync(id, e, ct)))
            .WithSummary("Erfasst eingegangene Komponenten und legt ihre Lebensläufe an");
    }

    private static void Lebenslaeufe(RouteGroupBuilder g)
    {
        g.MapGet("", (LebenslaufDienst dienst, CancellationToken ct) => dienst.AlleAsync(ct));
        g.MapGet("/{id:int}", async (int id, LebenslaufDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.DetailAsync(id, ct)))
            .WithSummary("Vorgänge eines Lebenslaufs, der neueste zuerst");
        g.MapGet("/nummern", (int anzahl, LebenslaufDienst dienst, CancellationToken ct) => dienst.NummernAsync(anzahl, ct))
            .WithSummary("Vorschlag für die nächsten Nummern");
        g.MapGet("/code/{code}", (string code, LebenslaufDienst dienst, CancellationToken ct) => dienst.MitCodeAsync(code, ct))
            .WithSummary("Lebenslauf zu einem gescannten Code oder einer Nummer");
        g.MapPut("/{id:int}", async (int id, LebenslaufEingabe e, LebenslaufDienst dienst, CancellationToken ct) =>
            await dienst.SpeichernAsync(id, e, ct) ? Results.NoContent() : Results.NotFound());
        g.MapPut("/{id:int}/vorgaenge/{vorgangId:int}", async (int id, int vorgangId, VorgangEingabe e, LebenslaufDienst dienst, CancellationToken ct) =>
            await dienst.EingangAendernAsync(id, vorgangId, e, ct) ? Results.NoContent() : Results.NotFound());
        g.MapDelete("/{id:int}/vorgaenge/{vorgangId:int}", async (int id, int vorgangId, LebenslaufDienst dienst, CancellationToken ct) =>
            await dienst.VorgangZuruecknehmenAsync(id, vorgangId, ct) ? Results.NoContent() : Results.NotFound())
            .WithSummary("Nimmt den letzten Vorgang zurück, nur Eingang, Versand oder Hinweis");
        g.MapPost("/{id:int}/hinweise", async (int id, HinweisEingabe e, LebenslaufDienst dienst, CancellationToken ct) =>
            await dienst.HinweisAnlegenAsync(id, e, ct) is { } neu ? Results.Created((string?)null, new NeueId(neu)) : Results.NotFound())
            .WithSummary("Trägt einen Hinweis in den Lebenslauf ein");
        g.MapPost("/{id:int}/vorgaenge/{vorgangId:int}/dokumente", async (int id, int vorgangId, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            await dienst.FuerVorgangAnlegenAsync(id, vorgangId, name, art, anfrage.Body, benutzer, ct) is { } neu ? Results.Created((string?)null, new NeueId(neu)) : Results.NotFound())
            .WithSummary("Die Datei steht unverändert im Anfragetext");
    }

    private static void Pruefplaene(RouteGroupBuilder g)
    {
        g.MapGet("", (PruefplanDienst dienst, CancellationToken ct, bool auchInaktive = false) => dienst.AlleAsync(auchInaktive, ct))
            .WithSummary("Alle Reparatur-Leistungen, auch ohne Prüfplan");
        g.MapGet("/{leistungId:int}", async (int leistungId, PruefplanDienst dienst, CancellationToken ct) => OderNichtGefunden(await dienst.DetailAsync(leistungId, ct)))
            .WithSummary("Prüfschritte und Dokumente zu einer Leistung");
        g.MapPut("/{leistungId:int}", async (int leistungId, PruefplanEingabe e, PruefplanDienst dienst, CancellationToken ct) =>
            await dienst.KopfSpeichernAsync(leistungId, e, ct) ? Results.NoContent() : Results.NotFound());
        g.MapPost("/{leistungId:int}/schritte", async (int leistungId, PruefschrittEingabe e, PruefplanDienst dienst, CancellationToken ct) =>
            await dienst.SchrittSpeichernAsync(leistungId, null, e, ct) is { } neu ? Results.Created((string?)null, new NeueId(neu)) : Results.NotFound());
        g.MapPut("/{leistungId:int}/schritte/{schrittId:int}", async (int leistungId, int schrittId, PruefschrittEingabe e, PruefplanDienst dienst, CancellationToken ct) =>
            await dienst.SchrittSpeichernAsync(leistungId, schrittId, e, ct) is null ? Results.NotFound() : Results.NoContent());
        g.MapPut("/{leistungId:int}/schritte/{schrittId:int}/position", async (int leistungId, int schrittId, VerschiebenEingabe e, PruefplanDienst dienst, CancellationToken ct) =>
            await dienst.VerschiebenAsync(leistungId, schrittId, e, ct) ? Results.NoContent() : Results.NotFound())
            .WithSummary("Verschiebt einen Prüfschritt um eine Stelle");
        g.MapPost("/{leistungId:int}/dokumente", (int leistungId, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            AnhaengenAsync(leistungId, null, name, art, anfrage, dienst, benutzer, ct)).WithSummary("Die Datei steht unverändert im Anfragetext");
        g.MapPost("/{leistungId:int}/schritte/{schrittId:int}/dokumente", (int leistungId, int schrittId, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, CancellationToken ct, string? benutzer = null) =>
            AnhaengenAsync(leistungId, schrittId, name, art, anfrage, dienst, benutzer, ct)).WithSummary("Die Datei steht unverändert im Anfragetext");

        static async Task<IResult> AnhaengenAsync(int leistungId, int? schrittId, string name, DokumentArt art, HttpRequest anfrage, DokumentDienst dienst, string? benutzer, CancellationToken ct) =>
            await dienst.FuerPruefplanAnlegenAsync(leistungId, schrittId, name, art, anfrage.Body, benutzer, ct) is { } neu ? Results.Created((string?)null, new NeueId(neu)) : Results.NotFound();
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
