using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

[JsonConverter(typeof(JsonStringEnumConverter<DokumentArt>))]
public enum DokumentArt
{
    Bild = 1,
    Pdf = 2,
}

public record DokumentZeile(int Id, string Name, DokumentArt Art);
public record DokumentAenderung(string Name);

public static class DokumentGrenzen
{
    public const int MaxMegabyte = 20;
    public const int MaxBytes = MaxMegabyte * 1024 * 1024;
}
