using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

/// <summary>Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Rechnungsverfahren>))]
public enum Rechnungsverfahren
{
    Papier = 1,
    Email = 2,
}

/// <summary>Angaben, die ein Standort vom übergeordneten Kunden übernimmt. Leer bedeutet dort übernommen, ganz oben keine Angabe.</summary>
public record KundeAngaben(string? Kuerzel = null, string? Ansprechpartner = null, string? Rechnungsanschrift = null, string? Lieferanschrift = null,
    Rechnungsverfahren? Rechnungsverfahren = null, string? RechnungEmail = null, string? UstId = null, string? LieferantenNr = null, string? Anmerkung = null)
{
    /// <summary>Füllt leere Angaben mit denen des übergeordneten Kunden.</summary>
    public KundeAngaben Ergaenzt(KundeAngaben oben) => new(Kuerzel ?? oben.Kuerzel, Ansprechpartner ?? oben.Ansprechpartner,
        Rechnungsanschrift ?? oben.Rechnungsanschrift, Lieferanschrift ?? oben.Lieferanschrift, Rechnungsverfahren ?? oben.Rechnungsverfahren,
        RechnungEmail ?? oben.RechnungEmail, UstId ?? oben.UstId, LieferantenNr ?? oben.LieferantenNr, Anmerkung ?? oben.Anmerkung);
}

public record KundeEingabe(string Name, KundeAngaben Angaben, int? ParentId = null, bool? AktivKz = null);
/// <summary>Name ist nur der eigene Teil, z.B. Dresden. Im Anzeigenamen stehen die der übergeordneten Kunden davor, z.B. JCI Dresden. Wirksam enthält auch deren Angaben.</summary>
public record KundeDto(int Id, string Name, string Anzeigename, int? ParentId, KundeAngaben Eigene, KundeAngaben Wirksam, bool AktivKz);

/// <summary>Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AuftragStatus>))]
public enum AuftragStatus
{
    Angeboten = 1,
    Beauftragt = 2,
    InArbeit = 3,
    Versendet = 4,
    Abgerechnet = 5,
    Storniert = 6,
}

/// <summary>Übergeordneter Status, ergibt sich immer aus dem Status.</summary>
public enum AuftragGruppe
{
    Offen,
    InBearbeitung,
    Abgeschlossen,
}

public static class AuftragRegeln
{
    /// <summary>Beim Wechsel in diesen Status verlassen die Komponenten das Haus.</summary>
    public static bool MitVersand(AuftragStatus status) => status is AuftragStatus.Versendet or AuftragStatus.Abgerechnet;

    public const decimal MaxMenge = 999_999m;

    public static AuftragGruppe Gruppe(AuftragStatus status) => status switch
    {
        AuftragStatus.Angeboten or AuftragStatus.Beauftragt => AuftragGruppe.Offen,
        AuftragStatus.InArbeit or AuftragStatus.Versendet => AuftragGruppe.InBearbeitung,
        _ => AuftragGruppe.Abgeschlossen,
    };

    /// <summary>Der übliche nächste Schritt. Null, wenn der Auftrag abgeschlossen ist.</summary>
    public static AuftragStatus? Naechster(AuftragStatus status) => Gruppe(status) == AuftragGruppe.Abgeschlossen ? null : status + 1;

    public static string Text(AuftragStatus status) => status switch
    {
        AuftragStatus.InArbeit => "in Arbeit",
        _ => status.ToString().ToLowerInvariant(),
    };

    public static string Text(AuftragGruppe gruppe) => gruppe == AuftragGruppe.InBearbeitung ? "In Bearbeitung" : gruppe.ToString();
}

/// <summary>
/// Den Benutzer braucht nur ein Statuswechsel, der Komponenten versendet. Ist AngezeigterStatus gleich Status, wurde er nicht geändert
/// und der gespeicherte bleibt, auch wenn ihn inzwischen z.B. ein Eingang gesetzt hat.
/// </summary>
public record AuftragEingabe(int KundeId, AuftragStatus Status = AuftragStatus.Beauftragt, string? KundenAuftragNr = null, DateOnly? Auftragseingang = null, string? Bemerkung = null,
    string? Benutzer = null, AuftragStatus? AngezeigterStatus = null);
/// <summary>StatusSeit ist in UTC. Kunde ist der ganze Name mit den übergeordneten Kunden.</summary>
public record AuftragDto(int Id, int Nummer, int KundeId, string Kunde, AuftragStatus Status, DateTime StatusSeit, string? KundenAuftragNr, DateOnly Anlagedatum,
    DateOnly? Auftragseingang, string? Bemerkung, int Positionen, int Erledigt);

/// <summary>Ohne Preis gilt der Preis der Leistung.</summary>
public record AuftragPosEingabe(int LeistungId, decimal Menge, decimal? Preis = null, string? KundenPosition = null, bool ErledigtKz = false);
/// <summary>Eingegangen zählt die erfassten Komponenten, auch wenn sie schon wieder versendet sind.</summary>
public record AuftragPosDto(int Id, int LeistungId, string Leistung, decimal Menge, decimal Preis, string? KundenPosition, bool ErledigtKz, int Eingegangen = 0);

/// <summary>BeiUns zählt die Komponenten, die noch nicht versendet sind.</summary>
public record AuftragDetail(List<AuftragPosDto> Positionen, List<DokumentZeile> Dokumente, int BeiUns = 0);

/// <summary>Bedarf aller noch nicht erledigten Positionen. OhneStueckliste nennt die Leistungen, die dabei nicht geprüft werden konnten.</summary>
public record AuftragBedarf(List<Verfuegbarkeit> Teile, List<string> OhneStueckliste);
