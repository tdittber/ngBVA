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

    private async Task<(int? Ort, DateTime? AmTeil, int? Teil, DateTime? AmOrt)> LetzteAsync(TeiTeil teil, TeiLagerort ort)
    {
        await using var db = datenbank.Neu();
        var t = await db.Teile.SingleAsync(x => x.Id == teil.Id);
        var l = await db.Lagerorte.SingleAsync(x => x.Id == ort.Id);
        return (t.LetzterLagerortId, t.LetzteBuchungAm, l.LetztesTeilId, l.LetzteBuchungAm);
    }

    private async Task<Buchungsart?> LetzteArtAsync(TeiTeil teil)
    {
        await using var db = datenbank.Neu();
        return (await db.Teile.SingleAsync(x => x.Id == teil.Id)).LetzteBuchungsart;
    }

    [Fact]
    public async Task Trigger_merkt_sich_die_letzte_Buchung()
    {
        var (db, teil, a, b) = await AufbauAsync();
        Assert.Equal((null, null, null, null), await LetzteAsync(teil, a));
        Assert.Null(await LetzteArtAsync(teil));

        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 10, "test");
        await dienst.BuchenAsync(teil.Id, b.Id, Buchungsart.Zugang, 10, "test");
        Assert.Equal(Buchungsart.Zugang, await LetzteArtAsync(teil));
        var id = await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Abgang, 1, "test");
        await using var neu = datenbank.Neu();
        var zeitpunkt = (await neu.Buchungen.SingleAsync(x => x.Id == id)).Zeitpunkt;
        Assert.Equal((a.Id, zeitpunkt, teil.Id, zeitpunkt), await LetzteAsync(teil, a));
        Assert.Equal(Buchungsart.Abgang, await LetzteArtAsync(teil));

        // In beide Richtungen, damit die Reihenfolge nicht zufällig stimmt.
        await dienst.UmbuchenAsync(teil.Id, a.Id, b.Id, 1, "test");
        Assert.Equal(b.Id, (await LetzteAsync(teil, b)).Ort);
        Assert.Equal(Buchungsart.Zugang, await LetzteArtAsync(teil));
        await dienst.UmbuchenAsync(teil.Id, b.Id, a.Id, 1, "test");
        Assert.Equal(a.Id, (await LetzteAsync(teil, a)).Ort);
    }

    [Fact]
    public async Task Trigger_laesst_eine_spaetere_Buchung_stehen()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var spaeter = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
        foreach (var (ort, zeitpunkt) in new[] { (a, spaeter), (b, spaeter.AddDays(-1)) })
        {
            db.Buchungen.Add(new() { TeilId = teil.Id, LagerortId = ort.Id, Buchungsart = Buchungsart.Zugang, Menge = 1, Zeitpunkt = zeitpunkt, Benutzer = "test" });
            await db.SaveChangesAsync();
        }
        Assert.Equal((a.Id, spaeter, teil.Id, spaeter), await LetzteAsync(teil, a));
        Assert.Equal((a.Id, spaeter, teil.Id, spaeter.AddDays(-1)), await LetzteAsync(teil, b));
    }

    [Fact]
    public async Task Gegenlaeufige_Umbuchungen_blockieren_sich_nicht()
    {
        var (db, teil, a, b) = await AufbauAsync();
        var anderes = Testdaten.Teil();
        db.Add(anderes);
        await db.SaveChangesAsync();
        var dienst = new BuchungDienst(db);
        await dienst.BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 100, "test");
        await dienst.BuchenAsync(anderes.Id, b.Id, Buchungsart.Zugang, 100, "test");

        async Task Umbuchen(int teilId, int von, int nach)
        {
            await using var eigene = datenbank.Neu();
            for (var i = 0; i < 50; i++)
                await new BuchungDienst(eigene).UmbuchenAsync(teilId, von, nach, 1, "test");
        }
        async Task Einbuchen()
        {
            await using var eigene = datenbank.Neu();
            for (var i = 0; i < 50; i++)
                await new BuchungDienst(eigene).BuchenAsync(teil.Id, i % 2 == 0 ? a.Id : b.Id, Buchungsart.Zugang, 1, "test");
        }
        await Task.WhenAll(Umbuchen(teil.Id, a.Id, b.Id), Umbuchen(anderes.Id, b.Id, a.Id), Einbuchen());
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
    public async Task Buchung_kann_nicht_geloescht_werden()
    {
        var (db, teil, a, _) = await AufbauAsync();
        await new BuchungDienst(db).BuchenAsync(teil.Id, a.Id, Buchungsart.Zugang, 5, "test");

        db.Remove(await db.Buchungen.SingleAsync(x => x.TeilId == teil.Id));

        await Assert.ThrowsAsync<RegelverletzungException>(() => db.SaveChangesAsync());
        Assert.Equal(5m, await db.GesamtbestandAsync(teil.Id));
    }
}
