using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

/// <summary>Attributive Schritte sind IO oder NIO, messende haben einen Messwert mit Grenzen. Die Werte stehen in der Datenbank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pruefart>))]
public enum Pruefart
{
    Attributiv = 1,
    Messend = 2,
}

public static class PruefplanRegeln
{
    public static string Text(Pruefart art) => art == Pruefart.Messend ? "messend" : "attributiv";
}

public record PruefplanEingabe(bool EingangspruefungKz, string Benutzer);
/// <summary>Messende Schritte brauchen eine Einheit und mindestens eine Grenze, attributive haben beides nicht.</summary>
public record PruefschrittEingabe(string Bezeichnung, Pruefart Art, string Benutzer, string? Vorgabe = null,
    decimal? UntereGrenze = null, decimal? ObereGrenze = null, int? EinheitId = null, bool? AktivKz = null);
public record VerschiebenEingabe(bool NachOben, string Benutzer);
/// <summary>Einheit eines aktiven Katalogs zur Auswahl.</summary>
public record EinheitAuswahl(int Id, string Bezeichnung, string Katalog);

/// <summary>Eine Zeile je Reparatur-Leistung. Ohne GeaendertAm (UTC) gibt es noch keinen Prüfplan. Schritte zählt die aktiven.</summary>
public record PruefplanDto(int LeistungId, string Leistung, bool AktivKz, int Schritte, bool EingangspruefungKz, DateTime? GeaendertAm, string? GeaendertVon);

public record PruefschrittDto(int Id, string Bezeichnung, Pruefart Art, string? Vorgabe, decimal? UntereGrenze, decimal? ObereGrenze,
    int? EinheitId, string? Einheit, bool AktivKz, List<DokumentZeile> Dokumente);
/// <summary>Aktive Schritte in ihrer Reihenfolge, danach die inaktiven. Ohne Prüfplan sind beide Listen leer.</summary>
public record PruefplanDetail(List<PruefschrittDto> Schritte, List<DokumentZeile> Dokumente);
