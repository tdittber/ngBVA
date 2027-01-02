using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

/// <summary>Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Vorgangsart>))]
public enum Vorgangsart
{
    Eingang = 1,
    Reparatur = 2,
    Pruefung = 3,
    Versand = 4,
    Hinweis = 5,
}

/// <summary>Ergebnis einer Prüfung. Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pruefstatus>))]
public enum Pruefstatus
{
    Io = 1,
    Nio = 2,
}

/// <summary>Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Garantie>))]
public enum Garantie
{
    Offen = 1,
    Ja = 2,
    Nein = 3,
}

public static class LebenslaufRegeln
{
    /// <summary>In der Reihenfolge der Auswahl.</summary>
    public static readonly Garantie[] Garantien = [Garantie.Nein, Garantie.Offen, Garantie.Ja];

    public static string Text(Garantie garantie) => garantie switch { Garantie.Ja => "ja", Garantie.Nein => "nein", _ => "offen" };
    public static string Text(Vorgangsart art) => art == Vorgangsart.Pruefung ? "Prüfung" : art.ToString();
    /// <summary>Nur was sich ohne Folgen zurücknehmen lässt, und nur als letzter Vorgang.</summary>
    public static bool Zuruecknehmbar(Vorgangsart art) => art is Vorgangsart.Eingang or Vorgangsart.Versand or Vorgangsart.Hinweis;
    /// <summary>Ohne Prüfung ist der Gesamtstatus nicht definiert.</summary>
    public static string Text(Pruefstatus? status) => status switch { Pruefstatus.Io => "IO", Pruefstatus.Nio => "NIO", _ => "n.D." };
}

/// <summary>Ohne Nummer vergibt ngBVA die nächste freie, ebenso für einen Vorschlag, der inzwischen vergeben ist.</summary>
public record EingangNeu(int PosId, string? Nummer = null, bool VorschlagKz = false);
/// <summary>Eine Komponente, die schon einen Lebenslauf hat.</summary>
public record EingangBekannt(int KomponenteId, int PosId, Garantie Garantie = Garantie.Nein);
public record EingangEingabe(List<EingangNeu> Neue, List<EingangBekannt> Bekannte, string Benutzer);
/// <summary>Die neuen Lebensläufe in der Reihenfolge der Eingabe.</summary>
public record EingangErgebnis(List<int> NeueIds);

public record LebenslaufEingabe(string? Seriennummer = null, bool KlaerungKz = false);
/// <summary>Angaben zu einem Eingang. Bei Garantie „Ja“ entsteht im Auftrag eine eigene Position ohne Preis.</summary>
public record VorgangEingabe(string? Fehlerbeschreibung = null, Garantie? Garantie = null);
/// <summary>Freier Text im Lebenslauf.</summary>
public record HinweisEingabe(string Text, string Benutzer);

/// <summary>Der Auftrag ist nur gesetzt, solange die Komponente bei uns ist. Leistung ist die des letzten Eingangs.
/// Der Gesamtstatus kommt aus der Prüfung, wenn sie der letzte Vorgang vor einem Versand ist. Hinweise zählen dabei nicht. Sonst ist er nicht definiert (null).</summary>
public record LebenslaufDto(int Id, string Nummer, string Kennung, int KundeId, string Kunde, string? Seriennummer, bool KlaerungKz, string Leistung,
    int? AuftragId, int? AuftragNummer, Vorgangsart LetzterVorgang, DateTime LetzterZeitpunkt, DateTime? LetzterVersand, Pruefstatus? Gesamtstatus = null);

public record VorgangDto(int Id, Vorgangsart Art, DateTime Zeitpunkt, string Benutzer, int? AuftragId, int? AuftragNummer, string? Leistung,
    string? Fehlerbeschreibung, Garantie? Garantie, string? Beschreibung, List<DokumentZeile> Dokumente);
/// <summary>Der neueste Vorgang steht zuerst.</summary>
public record LebenslaufDetail(List<VorgangDto> Vorgaenge);
