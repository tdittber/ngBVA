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

    [Fact]
    public void Familien_stehen_unter_ihrer_uebergeordneten_Familie()
    {
        FamilieDto[] familien = [new(1, "Widerstand", 3, true), new(2, "Elko", 4, true), new(3, "Bauteil", null, true), new(4, "Kondensator", 3, true), new(5, "Waise", 99, true)];
        Assert.Equal(["0Bauteil", "1Kondensator", "2Elko", "1Widerstand", "0Waise"],
            FamilieBaum.Sortieren(familien).Select(k => $"{k.Tiefe}{k.Familie.Bezeichnung}"));
    }
}
