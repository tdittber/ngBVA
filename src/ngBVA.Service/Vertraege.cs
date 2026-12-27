using ngBVA.Daten.Entitaeten;

namespace ngBVA.Service;

// Bei Änderungen (PUT) gilt: AktivKz = null lässt das Kennzeichen unverändert.

public record StammEingabe(string Bezeichnung, bool? AktivKz = null);
public record StammDto(int Id, string Bezeichnung, bool AktivKz);

public record FamilieEingabe(string Bezeichnung, int? ParentId = null, bool? AktivKz = null);
public record FamilieDto(int Id, string Bezeichnung, int? ParentId, bool AktivKz);

public record MerkmalNeu(string Bezeichnung, MerkmalTyp Typ, string? Einheit = null, int? KatalogId = null);
/// <summary>Typ und Katalog sind fest, sonst passen vorhandene Werte nicht mehr zum Merkmal.</summary>
public record MerkmalAenderung(string Bezeichnung, string? Einheit = null, bool? AktivKz = null);
public record MerkmalDto(int Id, string Bezeichnung, MerkmalTyp Typ, string? Einheit, int? KatalogId, bool AktivKz);
public record MerkmalwertEingabe(decimal? Zahl = null, string? Text = null, int? MerkmalWertId = null);

public record KatalogwertEingabe(string Wert);
public record KatalogwertDto(int Id, string Wert);

public record TeilEingabe(string Bezeichnung, int FamilieId, string? Beschreibung = null,
    decimal MinBestand = 0, decimal MaxBestand = 0, bool? AktivKz = null);

public record LieferantEingabe(string Name, string? Kontaktdaten = null, bool? AktivKz = null);
public record LieferantDto(int Id, string Name, string? Kontaktdaten, bool AktivKz);
public record LieferantTeilEingabe(int LieferantId, string? Artikelnummer, decimal Einzelpreis);

public record StuecklisteEingabe(string Bezeichnung, string? Beschreibung = null, bool? AktivKz = null);
public record StuecklisteDto(int Id, string Bezeichnung, string? Beschreibung, bool AktivKz);
public record PositionEingabe(int TeilId, decimal Menge, string? Position = null);
public record PositionDto(int Id, int TeilId, string Teil, decimal Menge, string? Position);

public record BuchungEingabe(int TeilId, int LagerortId, Buchungsart Buchungsart, decimal Menge, string Benutzer, string? Bemerkung = null);
public record UmbuchungEingabe(int TeilId, int VonLagerortId, int NachLagerortId, decimal Menge, string Benutzer, string? Bemerkung = null);
public record BuchungDto(int Id, int TeilId, string Teil, int LagerortId, string Lagerort, Buchungsart Buchungsart,
    decimal Menge, DateTime Zeitpunkt, string Benutzer, string? Bemerkung);

public record NeueId(int Id);
