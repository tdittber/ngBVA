using ngBVA.Daten.Dienste;

namespace ngBVA.Daten.Tests;

public class KomponenteNummerTests
{
    private static readonly DateOnly _tag = new(2027, 1, 1);

    [Fact]
    public void Zaehlt_je_Tag_ab_eins_und_nach_der_hoechsten_weiter()
    {
        Assert.Equal(["20270101001", "20270101002"], KomponenteNummer.Naechste(_tag, ["20261231007"], 2));
        Assert.Equal(["20270101006"], KomponenteNummer.Naechste(_tag, ["20270101002", "20270101005"], 1));
        Assert.Contains("keine Nummer", Assert.Throws<RegelverletzungException>(() => KomponenteNummer.Naechste(_tag, ["20270101998"], 2)).Message);
    }

    [Theory]
    [InlineData("2027010101")]
    [InlineData("20271301001")]
    [InlineData("20270101000")]
    [InlineData("2027010100A")]
    [InlineData("")]
    public void Falscher_Aufbau_wird_abgelehnt(string nummer) => Assert.Throws<RegelverletzungException>(() => KomponenteNummer.Pruefen(nummer));

    [Fact]
    public void Nummer_wird_ohne_Leerzeichen_uebernommen() => Assert.Equal("20240315001", KomponenteNummer.Pruefen(" 20240315001 "));
}
