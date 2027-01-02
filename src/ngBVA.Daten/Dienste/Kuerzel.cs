namespace ngBVA.Daten.Dienste;

/// <summary>Kürzel von Kunde und Leistung stehen in der Kennung. Nur diese Zeichen halten den QR-Code klein.</summary>
internal static class Kuerzel
{
    /// <summary>In Großbuchstaben und ohne Leerzeichen am Rand. Null, wenn es leer ist.</summary>
    public static string? Pruefen(string? wert)
    {
        if (string.IsNullOrWhiteSpace(wert))
            return null;
        var kuerzel = wert.Trim().ToUpperInvariant();
        return kuerzel.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)) ? kuerzel
            : throw new RegelverletzungException("Das Kürzel darf nur aus den Buchstaben A–Z und Ziffern bestehen.");
    }
}
