using System.Text.Json.Serialization;

namespace ngBVA.Daten.Entitaeten;

[JsonConverter(typeof(JsonStringEnumConverter<Buchungsart>))]
public enum Buchungsart
{
    Zugang = 1,
    Abgang = 2,
}

/// <summary>Bewegungsdaten. Die Menge ist immer positiv, die Richtung gibt die Buchungsart vor.</summary>
public class TeiBuchung
{
    public int Id { get; set; }
    public int TeilId { get; set; }
    public TeiTeil Teil { get; set; } = null!;
    public int LagerortId { get; set; }
    public TeiLagerort Lagerort { get; set; } = null!;
    public Buchungsart Buchungsart { get; set; }
    public decimal Menge { get; set; }
    /// <summary>Zeitpunkt in UTC.</summary>
    public DateTime Zeitpunkt { get; set; }
    public required string Benutzer { get; set; }
    public string? Bemerkung { get; set; }
}
