using System.Globalization;

namespace ngBVA.Daten.Dienste;

/// <summary>Nummer einer Komponente: Jahr, Monat, Tag und eine dreistellige laufende Nummer je Tag.</summary>
public static class KomponenteNummer
{
    private const int MaxJeTag = 999;

    public static string Praefix(DateOnly tag) => tag.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    public static string Pruefen(string? wert)
    {
        var nummer = wert?.Trim() ?? "";
        return nummer.Length == 11 && nummer.All(char.IsAsciiDigit) && !nummer.EndsWith("000")
            && DateOnly.TryParseExact(nummer[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? nummer
            : throw new RegelverletzungException($"Die Nummer „{nummer}“ ist nicht gültig. Sie besteht aus Jahr, Monat, Tag und drei Ziffern ab 001, z.B. 20270101001.");
    }

    /// <summary>Zählt nach der höchsten vergebenen Nummer des Tages weiter. Lücken bleiben, weil ihr Etikett schon gedruckt sein kann.</summary>
    public static List<string> Naechste(DateOnly tag, IReadOnlyCollection<string> vergeben, int anzahl)
    {
        var praefix = Praefix(tag);
        var letzte = vergeben.Where(n => n.StartsWith(praefix, StringComparison.Ordinal)).Select(n => int.Parse(n[8..], CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max();
        if (anzahl < 0 || anzahl > MaxJeTag - letzte)
            throw new RegelverletzungException($"Für {anzahl} Komponenten ist am {tag:dd.MM.yyyy} keine Nummer mehr frei.");
        return [.. Enumerable.Range(letzte + 1, anzahl).Select(n => $"{praefix}{n:000}")];
    }
}
