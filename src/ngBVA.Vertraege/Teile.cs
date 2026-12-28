namespace ngBVA.Vertraege;

/// <summary>Filter für ein Merkmal. Alle gesetzten Angaben müssen zutreffen. Von und Bis gelten in der Einheit EinheitId, ohne Angabe in der Basiseinheit (Faktor 1).</summary>
public record MerkmalFilter(int MerkmalId, decimal? Von = null, decimal? Bis = null, int? EinheitId = null, string? Text = null, int[]? MerkmalWertIds = null);

/// <summary>Eine Familie schließt ihre untergeordneten Familien ein.</summary>
public record TeileSuche(string? Text = null, int? FamilieId = null, MerkmalFilter[]? Merkmale = null,
    bool AuchInaktive = false, int Seite = 1, int SeitenGroesse = 50);

public record TeilZeile(int Id, string Bezeichnung, string? Beschreibung, int FamilieId, string Familie,
    decimal Bestand, decimal MinBestand, decimal MaxBestand, bool Mangel, bool AktivKz);
public record TeileSeite(int Gesamt, List<TeilZeile> Zeilen);

public record TeilMerkmalZeile(int MerkmalId, string Merkmal, string? Einheit, int? EinheitId, decimal? Zahl, string? Text, int? MerkmalWertId, string? Katalogwert);
public record TeilBestandZeile(int LagerortId, string Lagerort, decimal Menge);
public record TeilLieferantZeile(int Id, int LieferantId, string Lieferant, string? Artikelnummer, decimal Einzelpreis);
public record TeilStuecklisteZeile(int Id, int StuecklisteId, string Stueckliste, decimal Menge, string? Position);
public record TeilDetail(TeilZeile Teil, List<TeilMerkmalZeile> Merkmale, List<TeilBestandZeile> Bestaende, List<TeilLieferantZeile> Lieferanten,
    List<TeilStuecklisteZeile> Stuecklisten, List<DokumentZeile> Dokumente);

public record Verfuegbarkeit(int TeilId, string Teil, decimal Benoetigt, decimal Bestand, decimal Fehlt);
