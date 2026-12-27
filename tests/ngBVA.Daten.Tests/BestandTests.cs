using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Tests;

[Collection("Datenbank")]
public class BestandTests(Datenbank datenbank)
{
    private async Task<(BvaDbContext Db, TeiTeil Teil, TeiLagerort A, TeiLagerort B)> AufbauAsync()
    {
        var db = datenbank.Neu();
        var (teil, a, b) = (Testdaten.Teil(), Testdaten.Lagerort(), Testdaten.Lagerort());
        db.AddRange(teil, a, b);
        await db.SaveChangesAsync();
        return (db, teil, a, b);
    }

    [Fact]
    public async Task Teil_ohne_Buchung_hat_Bestand_null()
    {
        var (db, teil, _, _) = await AufbauAsync();
        Assert.Equal(0m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Bestand_ist_Zugaenge_minus_Abgaenge_je_Lagerort()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 10, "test");
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 3, "test");
        await dienst.BuchenAsync(teil.Id, b.Id, Buchungsart.Zugang, 5, "test");

        var bestand = await db.BestandJeLagerortAsync(teil.Id);

        Assert.Equal(2, bestand.Count);
        Assert.Contains(new Lagerbestand(a.Id, 7), bestand);
        Assert.Contains(new Lagerbestand(b.Id, 5), bestand);
        Assert.Equal(12m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Umbuchung_erzeugt_Abgang_und_Zugang()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 10, "test");
        await dienst.UmbuchenAsync(teil.Id, a.Id, b.Id, 4, "test");

        var bestand = await db.BestandJeLagerortAsync(teil.Id);

        Assert.Contains(new Lagerbestand(a.Id, 6), bestand);
        Assert.Contains(new Lagerbestand(b.Id, 4), bestand);
        Assert.Equal(3, await db.Buchungen.CountAsync(x => x.TeilId == teil.Id));
    }

    [Fact]
    public async Task Umbuchung_auf_denselben_Lagerort_wird_abgelehnt()
    {
        var (db, teil, a, _) = await AufbauAsync();
        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            new BuchungDienst(db).UmbuchenAsync(teil.Id, a.Id, a.Id, 1, "test"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Buchung_ohne_positive_Menge_wird_abgelehnt(int menge)
    {
        var (db, teil, a, _) = await AufbauAsync();
        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            new BuchungDienst(db).BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, menge, "test"));
    }

    [Fact]
    public async Task Buchung_auf_inaktives_Teil_wird_abgelehnt()
    {
        var (db, teil, a, _) = await AufbauAsync();
        teil.AktivKz = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            new BuchungDienst(db).BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 1, "test"));
    }

    [Fact]
    public async Task Buchung_auf_inaktiven_Lagerort_wird_abgelehnt()
    {
        var (db, teil, a, _) = await AufbauAsync();
        a.AktivKz = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            new BuchungDienst(db).BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 1, "test"));
    }

    [Fact]
    public async Task Abgang_ueber_den_Bestand_des_Lagerorts_wird_abgelehnt()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");
        await dienst.BuchenAsync(teil.Id, b.Id, Buchungsart.Zugang, 5, "test");

        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 6, "test"));

        Assert.Equal(10m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Abgang_des_gesamten_Bestands_ist_erlaubt()
    {
        var (db, teil, a, _) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 5, "test");
        Assert.Equal(0m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Umbuchung_ueber_den_Bestand_wird_abgelehnt()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");

        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            dienst.UmbuchenAsync(teil.Id, a.Id, b.Id, 6, "test"));

        Assert.Equal([new Lagerbestand(a.Id, 5)], await db.BestandJeLagerortAsync(teil.Id));
    }

    [Fact]
    public async Task Gleichzeitige_Abgaenge_machen_den_Bestand_nicht_negativ()
    {
        var (db, teil, a, _) = await AufbauAsync();
        await new BuchungDienst(db).BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");

        var erfolge = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var eigene = datenbank.Neu();
            try
            {
                await new BuchungDienst(eigene).BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 1, "test");
                return true;
            }
            catch (RegelverletzungException)
            {
                return false;
            }
        }));

        Assert.Equal(5, erfolge.Count(e => e));
        Assert.Equal(0m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Buchung_kann_geloescht_werden()
    {
        var (db, teil, a, _) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");
        var id = await db.Buchungen.Where(x => x.TeilId == teil.Id).Select(x => x.Id).SingleAsync();

        Assert.True(await dienst.LoeschenAsync(id));

        Assert.Equal(0m, await db.GesamtbestandAsync(teil.Id));
        Assert.False(await dienst.LoeschenAsync(id));
    }

    [Fact]
    public async Task Zugang_kann_nicht_geloescht_werden_wenn_der_Bestand_negativ_wuerde()
    {
        var (db, teil, a, _) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 3, "test");
        var zugang = await db.Buchungen.Where(x => x.TeilId == teil.Id && x.Menge == 5).Select(x => x.Id).SingleAsync();

        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.LoeschenAsync(zugang));

        Assert.Equal(2m, await db.GesamtbestandAsync(teil.Id));
    }

    [Fact]
    public async Task Buchung_eines_inaktiven_Teils_kann_nicht_geloescht_werden()
    {
        var (db, teil, a, _) = await AufbauAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 5, "test");
        teil.AktivKz = false;
        await db.SaveChangesAsync();
        var abgang = await db.Buchungen.Where(x => x.TeilId == teil.Id && x.Buchungsart == Buchungsart.Abgang).Select(x => x.Id).SingleAsync();

        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.LoeschenAsync(abgang));
    }
}
