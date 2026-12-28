using System.Globalization;

namespace ngBVA.Web;

/// <summary>Zahlen mit Komma oder Punkt als Dezimalzeichen. Tausenderzeichen sind nicht erlaubt, weil sie mehrdeutig wären.</summary>
public static class ZahlEingabe
{
    public static bool Lesen(string? text, out decimal zahl) => decimal.TryParse(text?.Trim().Replace(',', '.'),
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out zahl);

    public static string Anzeigen(decimal zahl) =>
        zahl.ToString("0.############", CultureInfo.InvariantCulture).Replace('.', ',');
}
