namespace ngBVA.Vertraege;

/// <summary>Filter für ein Merkmal. Alle gesetzten Angaben müssen zutreffen. Von und Bis gelten in der Einheit EinheitId, ohne Angabe in der Basiseinheit (Faktor 1).</summary>
public record MerkmalFilter(int MerkmalId, decimal? Von = null, decimal? Bis = null, int? EinheitId = null, string? Text = null, int[]? MerkmalWertIds = null);

/// <summary>Eine Familie schließt ihre untergeordneten Familien ein. Leere Werte stehen beim Sortieren immer am Ende.</summary>
public record TeileSuche(string? Text = null, int? FamilieId = null, MerkmalFilter[]? Merkmale = null,
    bool AuchInaktive = false, int Seite = 1, int SeitenGroesse = 50,
    TeilSpalte Sortierung = TeilSpalte.Bezeichnung, bool Absteigend = false);

/// <summary>LetzteBuchungAm ist in UTC. LetzterLagerort ist der Ort der letzten Buchung, bei einem Abgang liegt dort womöglich nichts mehr.</summary>
public record TeilZeile(int Id, string Bezeichnung, string? Beschreibung, int FamilieId, string Familie,
    decimal Bestand, decimal MinBestand, decimal MaxBestand, bool Mangel, bool AktivKz,
    DateTime? LetzteBuchungAm = null, string? LetzterLagerort = null, Buchungsart? LetzteBuchungsart = null);
public record TeileSeite(int Gesamt, List<TeilZeile> Zeilen);

public record TeilMerkmalZeile(int MerkmalId, string Merkmal, string? Einheit, int? EinheitId, decimal? Zahl, string? Text, int? MerkmalWertId, string? Katalogwert);
public record TeilBestandZeile(int LagerortId, string Lagerort, decimal Menge);
public record LagerortTeilZeile(int TeilId, string Teil, string? Beschreibung, string Familie, decimal Menge);
public record TeilLieferantZeile(int Id, int LieferantId, string Lieferant, string? Artikelnummer, decimal Einzelpreis);
public record TeilStuecklisteZeile(int Id, int StuecklisteId, string Stueckliste, decimal Menge, string? Position, string? Variante = null);
public record TeilDetail(TeilZeile Teil, List<TeilMerkmalZeile> Merkmale, List<TeilBestandZeile> Bestaende, List<TeilLieferantZeile> Lieferanten,
    List<TeilStuecklisteZeile> Stuecklisten, List<DokumentZeile> Dokumente);

public record Verfuegbarkeit(int TeilId, string Teil, decimal Benoetigt, decimal Bestand, decimal Fehlt, List<Entnahmeort> Lagerorte);
/// <summary>Lagerort mit Bestand eines Teils und der Menge, die dort entnommen werden sollte.</summary>
public record Entnahmeort(int LagerortId, string Lagerort, decimal Bestand, decimal Vorschlag);

public record Entnahme(int TeilId, int LagerortId, decimal Menge);
/// <summary>Bucht eine Stückliste Anzahl-mal aus. Mit Variante zusätzlich deren Teile.</summary>
public record AusbuchungEingabe(int Anzahl, string? Variante, List<Entnahme> Entnahmen, string Benutzer, string? Bemerkung = null);
