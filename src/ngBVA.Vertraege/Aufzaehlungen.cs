using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

[JsonConverter(typeof(JsonStringEnumConverter<MerkmalTyp>))]
public enum MerkmalTyp
{
    Variabel = 1,
    Attributiv = 2,
}

/// <summary>Spalten, nach denen die Teilesuche sortieren kann.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TeilSpalte>))]
public enum TeilSpalte
{
    Bezeichnung,
    Beschreibung,
    Familie,
    Bestand,
    MinBestand,
    MaxBestand,
    Mangel,
    LetzteBuchung,
    LetzterLagerort,
}

/// <summary>Spalten, nach denen die Buchungssuche sortieren kann.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BuchungSpalte>))]
public enum BuchungSpalte
{
    Zeitpunkt,
    Teil,
    Lagerort,
    Buchungsart,
    Menge,
    Benutzer,
    Bemerkung,
}

[JsonConverter(typeof(JsonStringEnumConverter<Buchungsart>))]
public enum Buchungsart
{
    Zugang = 1,
    Abgang = 2,
}
