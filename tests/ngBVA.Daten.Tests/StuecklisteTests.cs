using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Tests;

[Collection("Datenbank")]
public class StuecklisteTests(Datenbank datenbank)
{
    private async Task<(BvaDbContext Db, TeiStueckliste Liste, TeiTeil[] Teile, TeiLagerort[] Orte)> AufbauAsync()
    {
        var db = datenbank.Neu();
        var liste = new TeiStueckliste { Bezeichnung = Testdaten.Name("SL") };
        TeiTeil[] teile = [Testdaten.Teil(), Testdaten.Teil(), Testdaten.Teil()];
        TeiLagerort[] orte = [Testdaten.Lagerort(), Testdaten.Lagerort(), Testdaten.Lagerort()];
        db.Add(liste);
        db.AddRange(teile);
        db.AddRange(orte);
        await db.SaveChangesAsync();
        return (db, liste, teile, orte);
    }

    [Fact]
    public async Task Trigger_setzt_die_letzte_Aenderung_auch_bei_Positionen()
    {
        var (db, liste, teile, orte) = await AufbauAsync();
        var dienst = new StuecklisteDienst(db);
        async Task<DateTime> Stand()
        {
            await using var neu = datenbank.Neu();
            return (await neu.Stuecklisten.SingleAsync(x => x.Id == liste.Id)).GeaendertAm!.Value;
        }
        var stand = await Stand();
        Assert.InRange(stand, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        async Task Erwartet(bool geaendert, Func<Task> aktion)
        {
            await aktion();
            var neu = await Stand();
            Assert.Equal(geaendert, neu > stand);
            stand = neu;
        }

        int? pos = null;
        await Erwartet(true, async () => pos = await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[0].Id, 1)));
        await Erwartet(true, () => dienst.PositionSpeichernAsync(liste.Id, pos, new(teile[0].Id, 2)));
        await new BuchungDienst(db).BuchenAsync(teile[0].Id, orte[0].Id, Buchungsart.Zugang, 5, "test");
        await Erwartet(false, () => dienst.AusbuchenAsync(liste.Id, new(1, null, [new(teile[0].Id, orte[0].Id, 2)], "test")));
        await Erwartet(true, () => db.StuecklistePositionen.Where(x => x.Id == pos).ExecuteDeleteAsync());
        await Erwartet(true, () => db.Stuecklisten.Where(x => x.Id == liste.Id).ExecuteUpdateAsync(x => x.SetProperty(y => y.Beschreibung, "neu")));
    }

    [Fact]
    public async Task Variante_ergaenzt_die_immer_benoetigten_Teile()
    {
        var (db, liste, teile, _) = await AufbauAsync();
        var dienst = new StuecklisteDienst(db);
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[0].Id, 2, "C1", " "));
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[0].Id, 1, "C2", "Kein Ausgang"));
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[1].Id, 1, "Q1", " kein ausgang "));
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[2].Id, 1, "F1", "Sicherung"));

        async Task<(int, decimal)[]> Bedarf(int anzahl, string? variante) =>
            [.. (await dienst.VerfuegbarkeitAsync(liste.Id, anzahl, variante))!.Select(x => (x.TeilId, x.Fehlt)).Order()];
        async Task Erwartet((int, decimal)[] erwartet, int anzahl, string? variante)
        {
            var bedarf = await Bedarf(anzahl, variante);
            Assert.Equal(erwartet.Order(), bedarf);
        }
        await Erwartet([(teile[0].Id, 2)], 1, null);
        await Erwartet([(teile[0].Id, 6), (teile[1].Id, 2)], 2, "Kein Ausgang");
        await Erwartet([(teile[0].Id, 2), (teile[2].Id, 1)], 1, "Sicherung");
        Assert.Contains("Kein Ausgang, Sicherung", (await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.VerfuegbarkeitAsync(liste.Id, 1, "Fremd"))).Message);
    }

    [Fact]
    public async Task Vorschlag_nimmt_den_kleinsten_ausreichenden_Bestand_sonst_mehrere()
    {
        var (db, liste, teile, orte) = await AufbauAsync();
        var dienst = new StuecklisteDienst(db);
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[0].Id, 1));
        foreach (var (ort, menge) in new[] { (orte[0], 2), (orte[1], 10), (orte[2], 5) })
            await new BuchungDienst(db).BuchenAsync(teile[0].Id, ort.Id, Buchungsart.Zugang, menge, "test");

        async Task Erwartet(int anzahl, params decimal[] vorschlag)
        {
            var orteJeId = (await dienst.VerfuegbarkeitAsync(liste.Id, anzahl))!.Single().Lagerorte.ToDictionary(x => x.LagerortId, x => x.Vorschlag);
            Assert.Equal(vorschlag, orte.Select(o => orteJeId[o.Id]));
        }
        await Erwartet(1, 1, 0, 0);
        await Erwartet(4, 0, 0, 4);
        await Erwartet(12, 0, 10, 2);
        await Erwartet(20, 2, 10, 5);
    }

    [Fact]
    public async Task Ausbuchen_bucht_alles_oder_nichts()
    {
        var (db, liste, teile, orte) = await AufbauAsync();
        var (dienst, buchungen) = (new StuecklisteDienst(db), new BuchungDienst(db));
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[0].Id, 2));
        await dienst.PositionSpeichernAsync(liste.Id, null, new(teile[1].Id, 1, null, "V"));
        await buchungen.BuchenAsync(teile[0].Id, orte[0].Id, Buchungsart.Zugang, 3, "test");
        await buchungen.BuchenAsync(teile[0].Id, orte[1].Id, Buchungsart.Zugang, 3, "test");
        var (a, b) = (teile[0].Id, teile[1].Id);
        async Task Abgelehnt(string meldung, int anzahl, string? variante, params Entnahme[] entnahmen)
        {
            var fehler = await Assert.ThrowsAsync<RegelverletzungException>(() => new StuecklisteDienst(datenbank.Neu()).AusbuchenAsync(liste.Id, new(anzahl, variante, [.. entnahmen], "test")));
            Assert.Contains(meldung, fehler.Message);
            Assert.Equal(6, await db.GesamtbestandAsync(a));
        }

        await Abgelehnt("reicht nicht aus für: " + teile[1].Bezeichnung, 1, "V", new Entnahme(a, orte[0].Id, 2), new(b, orte[0].Id, 1));
        await buchungen.BuchenAsync(b, orte[2].Id, Buchungsart.Zugang, 5, "test");
        await Abgelehnt("werden 2 benötigt, eingetragen sind 1", 1, null, new Entnahme(a, orte[0].Id, 1));
        await Abgelehnt("werden 1 benötigt, eingetragen sind 0", 1, "V", new Entnahme(a, orte[0].Id, 2));
        await Abgelehnt("nur 3 vorhanden", 2, null, new Entnahme(a, orte[0].Id, 2), new(a, orte[0].Id, 2));
        await Abgelehnt("nur 0 vorhanden", 1, "V", new Entnahme(a, orte[0].Id, 2), new(b, orte[0].Id, 1));
        await Abgelehnt("inzwischen geändert", 1, null, new Entnahme(a, orte[0].Id, 2), new(b, orte[2].Id, 1));
        await Abgelehnt("nicht negativ", 1, null, new Entnahme(a, orte[0].Id, 3), new(a, orte[1].Id, -1));

        await dienst.AusbuchenAsync(liste.Id, new(2, "V", [new(a, orte[0].Id, 3), new(a, orte[1].Id, 1), new(a, orte[2].Id, 0), new(b, orte[2].Id, 2)], " Max ", "Auftrag 7"));
        Assert.Equal([new Lagerbestand(orte[0].Id, 0), new(orte[1].Id, 2)], (await db.BestandJeLagerortAsync(a)).OrderBy(x => x.LagerortId));
        Assert.Equal(3, await db.GesamtbestandAsync(b));
        var letzte = await db.Buchungen.OrderByDescending(x => x.Id).FirstAsync(x => x.TeilId == b);
        Assert.Equal(("Max", $"Stückliste {liste.Id} {liste.Bezeichnung}, 2-mal, Variante V: Auftrag 7"), (letzte.Benutzer, letzte.Bemerkung));
    }

    [Fact]
    public async Task Gleichzeitiges_Ausbuchen_blockiert_nicht_und_ueberzieht_keinen_Bestand()
    {
        var (db, liste, teile, orte) = await AufbauAsync();
        var gegenlaeufig = new TeiStueckliste { Bezeichnung = Testdaten.Name("SL") };
        db.Add(gegenlaeufig);
        await db.SaveChangesAsync();
        var dienst = new StuecklisteDienst(db);
        foreach (var teil in teile[..2])
        {
            await new BuchungDienst(db).BuchenAsync(teil.Id, orte[0].Id, Buchungsart.Zugang, 50, "test");
            await new BuchungDienst(db).BuchenAsync(teil.Id, orte[1].Id, Buchungsart.Zugang, 50, "test");
            await dienst.PositionSpeichernAsync(liste.Id, null, new(teil.Id, 1));
            await dienst.PositionSpeichernAsync(gegenlaeufig.Id, null, new(teil.Id, 1));
        }

        var gebucht = 0;
        async Task Ausbuchen(int listeId, int erstes, int zweites, int ort1, int ort2)
        {
            for (var i = 0; i < 40; i++)
            {
                await using var eigene = datenbank.Neu();
                await new StuecklisteDienst(eigene).AusbuchenAsync(listeId, new(1, null, [new(erstes, ort1, 1), new(zweites, ort2, 1)], "test"));
                Interlocked.Increment(ref gebucht);
            }
        }
        async Task Umbuchen()
        {
            for (var i = 0; i < 40; i++)
            {
                await using var eigene = datenbank.Neu();
                await new BuchungDienst(eigene).UmbuchenAsync(teile[i % 2].Id, orte[1].Id, orte[0].Id, 0.1m, "test");
            }
        }
        await Task.WhenAll(Ausbuchen(liste.Id, teile[0].Id, teile[1].Id, orte[0].Id, orte[1].Id),
            Ausbuchen(gegenlaeufig.Id, teile[1].Id, teile[0].Id, orte[0].Id, orte[1].Id), Umbuchen());
        Assert.Equal(80, gebucht);
        Assert.Equal(20, await db.GesamtbestandAsync(teile[0].Id));

        // Nur noch 20 vorhanden: von zwei gleichzeitigen Buchungen über je 15 darf nur eine gelingen.
        async Task<bool> Grosse()
        {
            await using var eigene = datenbank.Neu();
            var bedarf = (await new StuecklisteDienst(eigene).VerfuegbarkeitAsync(liste.Id, 15))!;
            var entnahmen = bedarf.SelectMany(b => b.Lagerorte.Select(o => new Entnahme(b.TeilId, o.LagerortId, o.Vorschlag))).ToList();
            try
            {
                await new StuecklisteDienst(eigene).AusbuchenAsync(liste.Id, new(15, null, entnahmen, "test"));
                return true;
            }
            catch (RegelverletzungException)
            {
                return false;
            }
        }
        var ergebnis = await Task.WhenAll(Grosse(), Grosse());
        Assert.Equal(1, ergebnis.Count(x => x));
        Assert.Equal(5, await db.GesamtbestandAsync(teile[0].Id));
    }
}
