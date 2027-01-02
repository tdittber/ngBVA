using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

/// <summary>Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Leistungsart>))]
public enum Leistungsart
{
    Reparatur = 1,
    Produkt = 2,
    Dienstleistung = 3,
}

public static class LeistungRegeln
{
    public const decimal MaxPreis = 9_999_999.99m;

    public static bool MitKuerzel(Leistungsart art) => art == Leistungsart.Reparatur;
    public static bool MitReparaturText(Leistungsart art) => art == Leistungsart.Reparatur;
    public static bool MitStueckliste(Leistungsart art) => art is Leistungsart.Reparatur or Leistungsart.Produkt;
}

/// <summary>Die Leistungsart zählt nur auf der obersten Ebene, darunter wird sie geerbt.</summary>
public record LeistungKategorieEingabe(string Bezeichnung, int? ParentId = null, Leistungsart? Leistungsart = null, bool? AktivKz = null);
/// <summary>Leistungsart ist die eigene oder die geerbte.</summary>
public record LeistungKategorieDto(int Id, string Bezeichnung, int? ParentId, Leistungsart Leistungsart, bool AktivKz);

/// <summary>Preis ist netto. Leere Texte für Rechnung und Lieferschein bedeuten, dass die Bezeichnung gilt.</summary>
public record LeistungEingabe(string Bezeichnung, int KategorieId, decimal Preis, string? Rechnungstext = null, string? Lieferscheintext = null,
    string? ReparaturText = null, int? StuecklisteId = null, int? Reihenfolge = null, bool? AktivKz = null, string? Kuerzel = null);
/// <summary>Kategorie ist der ganze Pfad, z.B. Reparatur / SMT.</summary>
public record LeistungDto(int Id, string Bezeichnung, int KategorieId, string Kategorie, Leistungsart Leistungsart, decimal Preis, string? Rechnungstext,
    string? Lieferscheintext, string? ReparaturText, int? StuecklisteId, int? Reihenfolge, bool AktivKz, string? Kuerzel = null);

public record PreislistePosition(string Bezeichnung, string Art, string? Beschreibung, decimal Preis);
