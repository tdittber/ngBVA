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
        "Teil", "Familie", "Merkmal", "Katalog", "Katalogwert", "Einheitenkatalog", "Lagerort", "Stueckliste", "Lieferant");

    [Theory]
    [MemberData(nameof(NichtLoeschbar))]
    public async Task Stammdaten_koennen_nicht_geloescht_werden(string art)
    {
        await using var db = datenbank.Neu();
        object satz = art switch
        {
            "Teil" => Testdaten.Teil(),
            "Familie" => Testdaten.Familie(),
            "Merkmal" => Testdaten.Variabel(),
            "Katalog" => Testdaten.Katalog(),
            "Katalogwert" => new TeiMerkmalWert { Wert = "radial", Katalog = Testdaten.Katalog() },
            "Einheitenkatalog" => new TeiEinheitKatalog { Bezeichnung = Testdaten.Name("Einheiten") },
            "Lagerort" => Testdaten.Lagerort(),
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
    public void Migration_entspricht_dem_Modell()
    {
        using var db = datenbank.Neu();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
