using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Tests;

[Collection("Datenbank")]
public class StammdatenTests(Datenbank datenbank)
{
    private async Task<(TeiTeil Teil, TeiLagerort Ort)> MitBestandAsync(BvaDbContext db, decimal abgang)
    {
        var (teil, ort) = (Testdaten.Teil(), Testdaten.Lagerort());
        db.AddRange(
            new TeiBuchung { Teil = teil, Lagerort = ort, Buchungsart = Buchungsart.Zugang, Menge = 5, Zeitpunkt = DateTime.UtcNow, Benutzer = "test" },
            new TeiBuchung { Teil = teil, Lagerort = ort, Buchungsart = Buchungsart.Abgang, Menge = abgang, Zeitpunkt = DateTime.UtcNow, Benutzer = "test" });
        await db.SaveChangesAsync();
        return (teil, ort);
    }

    public static TheoryData<string> NichtLoeschbar => new(
        "Teil", "Familie", "Merkmal", "Katalog", "Katalogwert", "Einheitenkatalog", "Lagerort", "Stueckliste", "Kategorie", "Lieferant", "Leistung", "Leistungskategorie", "Kunde", "Auftrag");

    [Theory]
    [MemberData(nameof(NichtLoeschbar))]
    public async Task Stammdaten_koennen_nicht_geloescht_werden(string art)
    {
        await using var db = datenbank.Neu();
        static AufKunde Kunde() => new() { Name = Testdaten.Name("Kunde"), Kuerzel = Testdaten.Name("K"), Rechnungsverfahren = Rechnungsverfahren.Papier };
        object satz = art switch
        {
            "Teil" => Testdaten.Teil(),
            "Familie" => Testdaten.Familie(),
            "Merkmal" => Testdaten.Variabel(),
            "Katalog" => Testdaten.Katalog(),
            "Katalogwert" => new TeiMerkmalWert { Wert = "radial", Katalog = Testdaten.Katalog() },
            "Einheitenkatalog" => new TeiEinheitKatalog { Bezeichnung = Testdaten.Name("Einheiten") },
            "Lagerort" => Testdaten.Lagerort(),
            "Kunde" => Kunde(),
            "Auftrag" => new AufAuftrag { Kunde = Kunde(), Nummer = 900_001, Status = AuftragStatus.Beauftragt, StatusSeit = DateTime.UtcNow },
            "Leistung" => new AufLeistung { Bezeichnung = Testdaten.Name("L"), KategorieId = 1 },
            "Leistungskategorie" => new AufLeistungKategorie { Bezeichnung = Testdaten.Name("LK"), ParentId = 1 },
            "Kategorie" => new TeiStuecklisteKategorie { Bezeichnung = Testdaten.Name("K") },
            "Stueckliste" => new TeiStueckliste { Bezeichnung = Testdaten.Name("SL") },
            _ => new TeiLieferant { Name = Testdaten.Name("Lieferant") },
        };
        db.Add(satz);
        await db.SaveChangesAsync();

        db.Remove(satz);

        await Assert.ThrowsAsync<RegelverletzungException>(() => db.SaveChangesAsync());
        Assert.Throws<RegelverletzungException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task Stuecklisten_Position_kann_geloescht_werden()
    {
        await using var db = datenbank.Neu();
        var pos = new TeiStuecklistePos { Teil = Testdaten.Teil(), Menge = 2, Position = "C1", Stueckliste = new() { Bezeichnung = Testdaten.Name("SL") } };
        db.Add(pos);
        await db.SaveChangesAsync();

        db.Remove(pos);
        await db.SaveChangesAsync();

        Assert.False(await db.StuecklistePositionen.AnyAsync(x => x.Id == pos.Id));
    }

    [Fact]
    public async Task Teil_mit_Restbestand_kann_nicht_deaktiviert_werden()
    {
        await using var db = datenbank.Neu();
        var (teil, _) = await MitBestandAsync(db, abgang: 3);
        teil.AktivKz = false;
        await Assert.ThrowsAsync<RegelverletzungException>(() => db.SaveChangesAsync());
        Assert.Throws<RegelverletzungException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task Lagerort_mit_Restbestand_kann_nicht_deaktiviert_werden()
    {
        await using var db = datenbank.Neu();
        var (_, ort) = await MitBestandAsync(db, abgang: 3);
        ort.AktivKz = false;
        await Assert.ThrowsAsync<RegelverletzungException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deaktiviertes_Teil_ohne_Bestand_wird_nicht_angezeigt()
    {
        await using var db = datenbank.Neu();
        var (teil, _) = await MitBestandAsync(db, abgang: 5);
        Assert.True(await db.Teile.Aktive().AnyAsync(x => x.Id == teil.Id));

        teil.AktivKz = false;
        await db.SaveChangesAsync();

        Assert.False(await db.Teile.Aktive().AnyAsync(x => x.Id == teil.Id));
        Assert.True(await db.Teile.AnyAsync(x => x.Id == teil.Id));
    }

    [Theory]
    [InlineData("Teil")]
    [InlineData("Lagerort")]
    [InlineData("Stueckliste")]
    public async Task Bezeichnung_ist_eindeutig(string art)
    {
        await using var db = datenbank.Neu();
        var name = Testdaten.Name("doppelt");
        object Satz() => art switch
        {
            "Teil" => new TeiTeil { Bezeichnung = name, Familie = Testdaten.Familie() },
            "Lagerort" => new TeiLagerort { Bezeichnung = name },
            _ => new TeiStueckliste { Bezeichnung = name },
        };
        db.AddRange(Satz(), Satz());
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Migration_uebernimmt_bisher_feste_Einheiten()
    {
        await using var db = datenbank.Neu("migration_einheiten");
        await db.GetService<IMigrator>().MigrateAsync("Teileverwaltung");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "teiFamilie" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'F', true);
            INSERT INTO "teiTeil" ("Id", "FamilieId", "Bezeichnung", "MinBestand", "MaxBestand", "AktivKz") VALUES (1, 1, 'T', 0, 0, true);
            INSERT INTO "teiMerkmal" ("Id", "Bezeichnung", "Typ", "Einheit", "AktivKz") VALUES (1, 'Kap', 1, 'µF', true), (2, 'Text', 1, NULL, true);
            INSERT INTO "teiTeilMerkmal" ("TeilId", "MerkmalId", "WertZahl", "WertText") VALUES (1, 1, 4.7, NULL), (1, 2, NULL, 'x');
            """);

        await db.Database.MigrateAsync();

        var werte = await db.TeilMerkmale.Include(x => x.Einheit).OrderBy(x => x.MerkmalId).ToListAsync();
        Assert.Equal((4.7m, "µF"), (werte[0].WertZahl!.Value, werte[0].Einheit!.Bezeichnung));
        Assert.Null(werte[1].EinheitId);
        Assert.Equal("µF", (await db.Merkmale.Include(x => x.EinheitKatalog).SingleAsync(x => x.Id == 1)).EinheitKatalog!.Bezeichnung);
    }

    [Fact]
    public async Task Migration_traegt_die_letzte_Buchung_nach_und_laesst_sich_zuruecknehmen()
    {
        await using var db = datenbank.Neu("migration_letzte_buchung");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("Dokumente");
        // Buchung 2 und 3 sind eine Umbuchung von Ort 1 nach Ort 2, bei der der Zugang die kleinere Id hat.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "teiFamilie" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'F', true);
            INSERT INTO "teiTeil" ("Id", "FamilieId", "Bezeichnung", "MinBestand", "MaxBestand", "AktivKz") VALUES (1, 1, 'T', 0, 0, true), (2, 1, 'Ohne', 0, 0, true);
            INSERT INTO "teiLagerort" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'A', true), (2, 'B', true);
            INSERT INTO "teiBuchung" ("Id", "TeilId", "LagerortId", "Buchungsart", "Menge", "Zeitpunkt", "Benutzer") VALUES
                (1, 1, 1, 'Zugang', 5, '2026-12-01Z', 'x'), (2, 1, 2, 'Zugang', 5, '2026-12-02Z', 'x'), (3, 1, 1, 'Abgang', 5, '2026-12-02Z', 'x');
            """);

        await db.Database.MigrateAsync();

        var am = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal([(1, 2, am), (2, null, null)], (await db.Teile.OrderBy(x => x.Id).ToListAsync()).Select(x => (x.Id, x.LetzterLagerortId, x.LetzteBuchungAm)));
        Assert.Equal([(1, 1, am), (2, 1, am)], (await db.Lagerorte.OrderBy(x => x.Id).ToListAsync()).Select(x => (x.Id, x.LetztesTeilId!.Value, x.LetzteBuchungAm!.Value)));

        await migrator.MigrateAsync("Dokumente");
        await db.Database.MigrateAsync();
    }

    [Fact]
    public async Task Migration_traegt_die_letzte_Buchungsart_nach_und_laesst_sich_zuruecknehmen()
    {
        await using var db = datenbank.Neu("migration_letzte_buchungsart");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("StuecklisteVariante");
        // Teil 1 wurde zuletzt ausgebucht, Teil 2 umgebucht, Teil 3 nie gebucht.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "teiFamilie" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'F', true);
            INSERT INTO "teiTeil" ("Id", "FamilieId", "Bezeichnung", "MinBestand", "MaxBestand", "AktivKz") VALUES (1, 1, 'T', 0, 0, true), (2, 1, 'U', 0, 0, true), (3, 1, 'Ohne', 0, 0, true);
            INSERT INTO "teiLagerort" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'A', true), (2, 'B', true);
            INSERT INTO "teiBuchung" ("Id", "TeilId", "LagerortId", "Buchungsart", "Menge", "Zeitpunkt", "Benutzer") VALUES
                (1, 1, 1, 'Zugang', 5, '2026-12-01Z', 'x'), (2, 1, 1, 'Abgang', 5, '2026-12-02Z', 'x'),
                (3, 2, 1, 'Zugang', 5, '2026-12-01Z', 'x'), (4, 2, 1, 'Abgang', 5, '2026-12-02Z', 'x'), (5, 2, 2, 'Zugang', 5, '2026-12-02Z', 'x');
            """);

        await db.Database.MigrateAsync();

        Assert.Equal([Buchungsart.Abgang, Buchungsart.Zugang, null], await db.Teile.OrderBy(x => x.Id).Select(x => x.LetzteBuchungsart).ToListAsync());

        // Nach dem Zurücknehmen muss der Trigger ohne die Spalte auskommen.
        await migrator.MigrateAsync("StuecklisteVariante");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "teiBuchung" ("Id", "TeilId", "LagerortId", "Buchungsart", "Menge", "Zeitpunkt", "Benutzer") VALUES (6, 3, 1, 'Zugang', 5, '2026-12-03Z', 'x');
            """);
        await db.Database.MigrateAsync();
        Assert.Equal(Buchungsart.Zugang, (await db.Teile.SingleAsync(x => x.Id == 3)).LetzteBuchungsart);
    }

    [Fact]
    public async Task Migration_uebernimmt_die_alphabetische_Reihenfolge_der_Merkmale()
    {
        await using var db = datenbank.Neu("migration_reihenfolge");
        await db.GetService<IMigrator>().MigrateAsync("LetzteBuchung");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "teiFamilie" ("Id", "Bezeichnung", "AktivKz") VALUES (1, 'F', true), (2, 'G', true);
            INSERT INTO "teiMerkmal" ("Id", "Bezeichnung", "Typ", "AktivKz") VALUES (1, 'C', 1, true), (2, 'A', 1, true), (3, 'B', 1, true);
            INSERT INTO "teiFamilieMerkmal" ("FamilieId", "MerkmalId") VALUES (1, 1), (1, 2), (1, 3), (2, 1);
            """);

        await db.Database.MigrateAsync();

        Assert.Equal([(1, 2, 1), (1, 3, 2), (1, 1, 3), (2, 1, 1)], (await db.FamilieMerkmale.OrderBy(x => x.FamilieId).ThenBy(x => x.Reihenfolge).ToListAsync())
            .Select(x => (x.FamilieId, x.MerkmalId, x.Reihenfolge)));
    }

    [Fact]
    public void Migration_entspricht_dem_Modell()
    {
        using var db = datenbank.Neu();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
