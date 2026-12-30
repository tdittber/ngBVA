using ngBVA.Web;

namespace ngBVA.Web.Tests;

public class HilfenTests
{
    [Theory]
    [InlineData("100", 100)]
    [InlineData(" 4,7 ", 4.7)]
    [InlineData("4.7", 4.7)]
    [InlineData("-0,5", -0.5)]
    public void Zahl_akzeptiert_Komma_und_Punkt(string text, double erwartet)
    {
        Assert.True(ZahlEingabe.Lesen(text, out var zahl));
        Assert.Equal((decimal)erwartet, zahl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10k")]
    [InlineData("1.000,5")]
    public void Zahl_lehnt_Mehrdeutiges_ab(string text) => Assert.False(ZahlEingabe.Lesen(text, out _));

    [Theory]
    [InlineData("2026-12-29T13:05:00Z", "29.12.2026 14:05")]
    [InlineData("2026-07-01T22:30:00Z", "02.07.2026 00:30")]
    public void Zeitpunkt_erscheint_in_deutscher_Zeit(string utc, string erwartet) =>
        Assert.Equal(erwartet, Zeit.Anzeigen(DateTime.Parse(utc, null, System.Globalization.DateTimeStyles.AdjustToUniversal)));

    [Theory]
    [InlineData("2026-12-29", "2026-12-28T23:00:00Z")]
    [InlineData("2026-07-01", "2026-06-30T22:00:00Z")]
    [InlineData("2026-03-29", "2026-03-28T23:00:00Z")]
    public void Tag_beginnt_um_Mitternacht_deutscher_Zeit(string tag, string erwartet) =>
        Assert.Equal(DateTimeOffset.Parse(erwartet), Zeit.Tagesbeginn(DateOnly.Parse(tag)));

    [Fact]
    public void Tabelle_sortiert_mit_leeren_Werten_am_Ende()
    {
        var tabelle = new Tabelle<(string Name, int? Zahl)>(new("Name", x => x.Name), new("Zahl", x => x.Zahl));
        (string, int?)[] saetze = [("b", 10), ("", 1), ("Ä", null), ("c", 9), ("a", 10)];
        string Namen() => string.Join(',', tabelle.Ordnen(saetze).Select(x => x.Name));
        Assert.Equal("a,Ä,b,c,", Namen());
        tabelle.SortierenNach(tabelle.Sortierung);
        Assert.Equal("c,b,Ä,a,", Namen());
        tabelle.SortierenNach(tabelle.Sichtbare.Last());
        Assert.Equal(",c,b,a,Ä", Namen());
        tabelle.SortierenNach(tabelle.Sortierung);
        Assert.Equal("b,a,c,,Ä", Namen());
    }

    [Fact]
    public void Familien_sortieren_absteigend_innerhalb_ihrer_Ebene()
    {
        FamilieDto[] familien = [new(1, "A", null, true), new(2, "B", null, true), new(3, "A1", 1, true), new(4, "A2", 1, true)];
        Assert.Equal(["B", "A", "A2", "A1"], FamilieBaum.Sortieren(familien, absteigend: true).Select(k => k.Familie.Bezeichnung));
    }

    [Fact]
    public void Familien_stehen_unter_ihrer_uebergeordneten_Familie()
    {
        FamilieDto[] familien = [new(1, "Widerstand", 3, true), new(2, "Elko", 4, true), new(3, "Bauteil", null, true), new(4, "Kondensator", 3, true), new(5, "Waise", 99, true)];
        Assert.Equal(["0Bauteil", "1Kondensator", "2Elko", "1Widerstand", "0Waise"],
            FamilieBaum.Sortieren(familien).Select(k => $"{k.Tiefe}{k.Familie.Bezeichnung}"));
    }
}
