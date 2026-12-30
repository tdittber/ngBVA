using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Dienste;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Tests;

[Collection("Datenbank")]
public class MerkmalTests(Datenbank datenbank)
{
    private static TeiFamilie FamilieMit(TeiFamilie? parent, params TeiMerkmal[] merkmale)
    {
        var familie = Testdaten.Familie(parent);
        familie.Merkmale.AddRange(merkmale.Select(m => new TeiFamilieMerkmal { Merkmal = m }));
        return familie;
    }

    [Fact]
    public async Task Familie_erbt_Merkmale_ueber_mehrere_Ebenen()
    {
        await using var db = datenbank.Neu();
        var (bauform, spannung, kapazitaet, fremd) = (Testdaten.Variabel(), Testdaten.Variabel(), Testdaten.Variabel(), Testdaten.Variabel());
        var bauteil = FamilieMit(null, bauform);
        var kondensator = FamilieMit(bauteil, spannung);
        var elko = FamilieMit(kondensator, kapazitaet);
        db.AddRange(elko, FamilieMit(bauteil, fremd));
        await db.SaveChangesAsync();

        var ids = (await new MerkmalDienst(db).MerkmaleDerFamilieAsync(elko.Id)).Select(m => m.Id);

        Assert.Equal(new[] { bauform.Id, spannung.Id, kapazitaet.Id }.Order(), ids.Order());
    }

    [Fact]
    public async Task Eigene_Merkmale_stehen_in_ihrer_Reihenfolge_vor_den_geerbten()
    {
        await using var db = datenbank.Neu();
        var m = Enumerable.Range(0, 6).Select(_ => Testdaten.Variabel()).ToArray();
        var (oben, mitte, unten) = (Testdaten.Familie(null), (TeiFamilie)null!, (TeiFamilie)null!);
        mitte = Testdaten.Familie(oben);
        unten = Testdaten.Familie(mitte);
        m[5].AktivKz = false;
        db.AddRange(m);
        db.AddRange(oben, mitte, unten);
        await db.SaveChangesAsync();
        var dienst = new MerkmalDienst(db);
        async Task<List<int>> Stellen(TeiFamilie f, bool nurEigene = false)
        {
            await using var neu = datenbank.Neu();
            return [.. (await new MerkmalDienst(neu).MerkmaleDerFamilieAsync(f.Id, nurEigene: nurEigene)).Select(x => Array.FindIndex(m, y => y.Id == x.Id))];
        }

        await dienst.ZuordnungenSetzenAsync(oben.Id, [m[1].Id, m[0].Id]);
        await dienst.ZuordnenAsync(mitte.Id, m[2].Id);
        await dienst.ZuordnenAsync(unten.Id, m[5].Id);
        await dienst.ZuordnungenSetzenAsync(unten.Id, [m[4].Id, m[1].Id, m[3].Id]);
        // 1 ist zugleich geerbt und zählt deshalb dort.
        Assert.Equal([4, 3, 2, 1, 0], await Stellen(unten));
        Assert.Equal([4, 1, 3], await Stellen(unten, nurEigene: true));

        await dienst.ZuordnungenSetzenAsync(unten.Id, [m[3].Id, m[4].Id]);
        Assert.Equal([3, 4, 2, 1, 0], await Stellen(unten));
        await dienst.ZuordnenAsync(unten.Id, m[0].Id);
        await dienst.ZuordnenAsync(unten.Id, m[3].Id);
        Assert.Equal([3, 4, 0], await Stellen(unten, nurEigene: true));
        // Die Zuordnung des inaktiven Merkmals ist beim Ersetzen erhalten geblieben.
        Assert.True(await db.FamilieMerkmale.AnyAsync(x => x.FamilieId == unten.Id && x.MerkmalId == m[5].Id));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.ZuordnungenSetzenAsync(-1, []));
    }

    [Fact]
    public async Task Inaktives_Merkmal_wird_nicht_geliefert()
    {
        await using var db = datenbank.Neu();
        var merkmal = Testdaten.Variabel();
        merkmal.AktivKz = false;
        var familie = FamilieMit(null, merkmal);
        db.Add(familie);
        await db.SaveChangesAsync();
        Assert.Empty(await new MerkmalDienst(db).MerkmaleDerFamilieAsync(familie.Id));
    }

    [Fact]
    public async Task Geerbtes_Merkmal_kann_gesetzt_und_geaendert_werden()
    {
        await using var db = datenbank.Neu();
        var merkmal = Testdaten.Variabel();
        var teil = Testdaten.Teil(FamilieMit(FamilieMit(null, merkmal)));
        db.Add(teil);
        await db.SaveChangesAsync();
        var dienst = new MerkmalDienst(db);

        await dienst.WertSetzenAsync(teil.Id, merkmal.Id, zahl: 100);
        await dienst.WertSetzenAsync(teil.Id, merkmal.Id, zahl: 220);

        await using var neu = datenbank.Neu();
        Assert.Equal(220m, (await neu.TeilMerkmale.SingleAsync(x => x.TeilId == teil.Id)).WertZahl);
    }

    [Fact]
    public async Task Merkmal_einer_fremden_Familie_wird_abgelehnt()
    {
        await using var db = datenbank.Neu();
        var (teil, fremd) = (Testdaten.Teil(), Testdaten.Variabel());
        db.AddRange(teil, fremd);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<RegelverletzungException>(() =>
            new MerkmalDienst(db).WertSetzenAsync(teil.Id, fremd.Id, zahl: 1));
    }

    [Fact]
    public async Task Attributives_Merkmal_nimmt_nur_Werte_des_eigenen_Katalogs()
    {
        await using var db = datenbank.Neu();
        var (eigen, fremd) = (Testdaten.Katalog("radial"), Testdaten.Katalog("axial"));
        var merkmal = Testdaten.Attributiv(eigen);
        var teil = Testdaten.Teil(FamilieMit(null, merkmal));
        db.AddRange(teil, fremd);
        await db.SaveChangesAsync();
        var dienst = new MerkmalDienst(db);

        await dienst.WertSetzenAsync(teil.Id, merkmal.Id, merkmalWertId: eigen.Werte[0].Id);

        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, merkmal.Id, merkmalWertId: fremd.Werte[0].Id));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, merkmal.Id, zahl: 1));
    }

    [Fact]
    public async Task Variables_Merkmal_braucht_genau_eine_Zahl_oder_einen_Text()
    {
        await using var db = datenbank.Neu();
        var merkmal = Testdaten.Variabel();
        var teil = Testdaten.Teil(FamilieMit(null, merkmal));
        db.Add(teil);
        await db.SaveChangesAsync();
        var dienst = new MerkmalDienst(db);

        await dienst.WertSetzenAsync(teil.Id, merkmal.Id, text: "low ESR");

        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, merkmal.Id));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, merkmal.Id, zahl: 1, text: "x"));
    }

    [Fact]
    public async Task Merkmal_mit_Einheiten_braucht_Zahl_und_Einheit_aus_dem_eigenen_Katalog()
    {
        await using var db = datenbank.Neu();
        var (eigene, fremde) = (Testdaten.Farad(), Testdaten.Farad());
        var (mit, ohne) = (Testdaten.Variabel(eigene), Testdaten.Variabel());
        var teil = Testdaten.Teil(FamilieMit(null, mit, ohne));
        db.AddRange(teil, fremde);
        await db.SaveChangesAsync();
        var dienst = new MerkmalDienst(db);

        await dienst.WertSetzenAsync(teil.Id, mit.Id, zahl: 4.7m, einheitId: eigene.Einheiten[1].Id);

        await using var neu = datenbank.Neu();
        var wert = await neu.TeilMerkmale.SingleAsync(x => x.TeilId == teil.Id);
        Assert.Equal((4.7m, eigene.Einheiten[1].Id), (wert.WertZahl!.Value, wert.EinheitId!.Value));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, mit.Id, zahl: 1));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, mit.Id, text: "x"));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, mit.Id, zahl: 1, einheitId: fremde.Einheiten[0].Id));
        await Assert.ThrowsAsync<RegelverletzungException>(() => dienst.WertSetzenAsync(teil.Id, ohne.Id, zahl: 1, einheitId: eigene.Einheiten[0].Id));
    }

    [Fact]
    public async Task Katalogwert_verschwindet_erst_wenn_alle_zugeordneten_Teile_inaktiv_sind()
    {
        await using var db = datenbank.Neu();
        var katalog = Testdaten.Katalog("benutzt", "frei");
        var merkmal = Testdaten.Attributiv(katalog);
        var familie = FamilieMit(null, merkmal);
        var (t1, t2) = (Testdaten.Teil(familie), Testdaten.Teil(familie));
        foreach (var t in new[] { t1, t2 })
            t.Merkmale.Add(new() { Merkmal = merkmal, MerkmalWert = katalog.Werte[0] });
        db.AddRange(t1, t2);
        await db.SaveChangesAsync();
        async Task<string[]> Sichtbar() =>
            (await new MerkmalDienst(db).SichtbareWerteAsync(katalog.Id)).Select(w => w.Wert).ToArray();

        t1.AktivKz = false;
        await db.SaveChangesAsync();
        Assert.Equal(["benutzt", "frei"], await Sichtbar());

        t2.AktivKz = false;
        await db.SaveChangesAsync();
        Assert.Equal(["frei"], await Sichtbar());
    }

    [Fact]
    public async Task Datenbank_lehnt_Merkmal_mit_zwei_Werten_ab()
    {
        await using var db = datenbank.Neu();
        var teil = Testdaten.Teil();
        teil.Merkmale.Add(new() { Merkmal = Testdaten.Variabel(), WertZahl = 1, WertText = "x" });
        db.Add(teil);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Datenbank_lehnt_attributives_Merkmal_ohne_Katalog_ab()
    {
        await using var db = datenbank.Neu();
        db.Add(new TeiMerkmal { Bezeichnung = Testdaten.Name("Merkmal"), Typ = MerkmalTyp.Attributiv });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
