namespace ngBVA.Vertraege;

// Bei Änderungen (PUT) gilt: AktivKz = null lässt das Kennzeichen unverändert.

public record StammEingabe(string Bezeichnung, bool? AktivKz = null);
public record StammDto(int Id, string Bezeichnung, bool AktivKz);
/// <summary>Teile ist die Anzahl verschiedener Teile, die an diesem Lagerort Bestand haben. LetzteBuchungAm ist in UTC.</summary>
public record LagerortDto(int Id, string Bezeichnung, bool AktivKz, int Teile,
    DateTime? LetzteBuchungAm = null, string? LetztesTeil = null) : StammDto(Id, Bezeichnung, AktivKz);

public record FamilieEingabe(string Bezeichnung, int? ParentId = null, bool? AktivKz = null);
public record FamilieDto(int Id, string Bezeichnung, int? ParentId, bool AktivKz);

public record MerkmalNeu(string Bezeichnung, MerkmalTyp Typ, int? EinheitKatalogId = null, int? KatalogId = null, int? StandardEinheitId = null);
/// <summary>Typ und Katalog sind fest. Der Einheiten-Katalog lässt sich ändern, solange kein Teil einen Wert hat.</summary>
public record MerkmalAenderung(string Bezeichnung, int? EinheitKatalogId = null, bool? AktivKz = null, int? StandardEinheitId = null);
public record MerkmalDto(int Id, string Bezeichnung, MerkmalTyp Typ, int? EinheitKatalogId, int? KatalogId, bool AktivKz, int? StandardEinheitId);
public record MerkmalwertEingabe(decimal? Zahl = null, string? Text = null, int? MerkmalWertId = null, int? EinheitId = null);

public record EinheitEingabe(string Bezeichnung, decimal Faktor);
public record EinheitDto(int Id, string Bezeichnung, decimal Faktor);

public record KatalogwertEingabe(string Wert);
public record KatalogwertDto(int Id, string Wert);

public record TeilEingabe(string Bezeichnung, int FamilieId, string? Beschreibung = null,
    decimal MinBestand = 0, decimal MaxBestand = 0, bool? AktivKz = null);

public record LieferantEingabe(string Name, string? Kontaktdaten = null, bool? AktivKz = null);
public record LieferantDto(int Id, string Name, string? Kontaktdaten, bool AktivKz);
public record LieferantTeilEingabe(int LieferantId, string? Artikelnummer, decimal Einzelpreis);

public record StuecklisteEingabe(string Bezeichnung, string? Beschreibung = null, bool? AktivKz = null, int? KategorieId = null);
public record StuecklisteKategorieEingabe(string Bezeichnung, int? ParentId = null, bool? AktivKz = null);
public record StuecklisteKategorieDto(int Id, string Bezeichnung, int? ParentId, bool AktivKz);
/// <summary>Kategorie ist der ganze Pfad, z.B. Reparatur / SMT. GeaendertAm ist in UTC und auch bei Änderungen an Positionen gesetzt.</summary>
public record StuecklisteDto(int Id, string Bezeichnung, string? Beschreibung, bool AktivKz, int? KategorieId = null, string? Kategorie = null, DateTime? GeaendertAm = null);
/// <summary>Ohne Variante wird das Teil immer benötigt, sonst nur bei dieser Variante.</summary>
public record PositionEingabe(int TeilId, decimal Menge, string? Position = null, string? Variante = null);
public record PositionDto(int Id, int TeilId, string Teil, decimal Menge, string? Position, string? Variante = null, string? Beschreibung = null);

public record BuchungEingabe(int TeilId, int LagerortId, Buchungsart Buchungsart, decimal Menge, string Benutzer, string? Bemerkung = null);
public record UmbuchungEingabe(int TeilId, int VonLagerortId, int NachLagerortId, decimal Menge, string Benutzer, string? Bemerkung = null);
public record BuchungDto(int Id, int TeilId, string Teil, int LagerortId, string Lagerort, Buchungsart Buchungsart,
    decimal Menge, DateTime Zeitpunkt, string Benutzer, string? Bemerkung);
/// <summary>Text sucht in Teil, Lagerort und Bemerkung. Von zählt mit, Bis nicht mehr. Ohne Angabe kommen die neuesten Buchungen zuerst.</summary>
public record BuchungSuche(string? Text = null, int? TeilId = null, Buchungsart? Buchungsart = null, DateTimeOffset? Von = null, DateTimeOffset? Bis = null,
    int Seite = 1, int SeitenGroesse = 50, BuchungSpalte Sortierung = BuchungSpalte.Zeitpunkt, bool Absteigend = true);
public record BuchungenSeite(int Gesamt, List<BuchungDto> Zeilen);

public record NeueId(int Id);
