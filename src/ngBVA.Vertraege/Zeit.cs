using System.Globalization;

namespace ngBVA.Vertraege;

/// <summary>Zeitpunkte kommen in UTC und werden in deutscher Zeit angezeigt, unabhängig von der Zeitzone des Servers.</summary>
public static class Zeit
{
    private static readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static string Anzeigen(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, _zone).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Monat in deutscher Zeit, z.B. März 2026.</summary>
    public static string Monat(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, _zone).ToString("MMMM yyyy", CultureInfo.GetCultureInfo("de-DE"));

    /// <summary>Tag in deutscher Zeit.</summary>
    public static DateOnly Tag(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, _zone));

    /// <summary>Mitternacht zu Beginn des Tages in deutscher Zeit.</summary>
    public static DateTimeOffset Tagesbeginn(DateOnly tag)
    {
        var beginn = tag.ToDateTime(TimeOnly.MinValue);
        return new(beginn, _zone.GetUtcOffset(beginn));
    }
}
