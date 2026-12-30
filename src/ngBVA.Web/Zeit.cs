using System.Globalization;

namespace ngBVA.Web;

/// <summary>Zeitpunkte kommen in UTC und werden in deutscher Zeit angezeigt, unabhängig von der Zeitzone des Servers.</summary>
public static class Zeit
{
    private static readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static string Anzeigen(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, _zone).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Mitternacht zu Beginn des Tages in deutscher Zeit.</summary>
    public static DateTimeOffset Tagesbeginn(DateOnly tag)
    {
        var beginn = tag.ToDateTime(TimeOnly.MinValue);
        return new(beginn, _zone.GetUtcOffset(beginn));
    }
}
