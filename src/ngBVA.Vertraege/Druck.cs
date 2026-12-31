using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

/// <summary>Dokumente, die sich drucken lassen. Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DruckDokument>))]
public enum DruckDokument
{
    Stueckliste = 1,
    Preisliste = 2,
}

public static class DruckTexte
{
    /// <summary>In Kopf und Fuß erlaubt, in geschweiften Klammern.</summary>
    public static readonly string[] Platzhalter = ["Titel", "Bezeichnung", "Datum", "Uhrzeit", "Monat", "Seite", "Seiten"];
    public const int MaxZeichen = 300;
    public const int MaxZeilen = 6;
    public const int MaxLogoMegabyte = 1;
    public const int MaxLogoBytes = MaxLogoMegabyte * 1024 * 1024;

    public static string Titel(DruckDokument dokument) => dokument switch
    {
        DruckDokument.Stueckliste => "Stückliste",
        DruckDokument.Preisliste => "Preisliste",
        _ => dokument.ToString(),
    };
}

/// <summary>Kopf und Fuß. Ohne Dokument ist es der Standard für alle Dokumente. KopfErsteSeiteKz: Der Kopf steht nur auf der ersten Seite, mit großem Logo.</summary>
public record DrucklayoutDto(int Id, string Bezeichnung, DruckDokument? Dokument, string? KopfLinks, string? KopfMitte, string? KopfRechts,
    string? FussLinks, string? FussMitte, string? FussRechts, bool AktivKz, int? LogoId = null, bool KopfErsteSeiteKz = false);
/// <summary>Das Dokument wird beim Anlegen festgelegt und lässt sich danach nicht ändern.</summary>
public record DrucklayoutEingabe(string Bezeichnung, DruckDokument? Dokument = null, string? KopfLinks = null, string? KopfMitte = null, string? KopfRechts = null,
    string? FussLinks = null, string? FussMitte = null, string? FussRechts = null, bool? AktivKz = null, bool KopfErsteSeiteKz = false);

/// <summary>Lagerorte mit Bestand, der größte zuerst.</summary>
public record DruckPosition(string? Position, string Teil, string? Beschreibung, List<string> Lagerorte, decimal Menge, string? Variante);
