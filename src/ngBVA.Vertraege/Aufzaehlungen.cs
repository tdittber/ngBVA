using System.Text.Json.Serialization;

namespace ngBVA.Vertraege;

[JsonConverter(typeof(JsonStringEnumConverter<MerkmalTyp>))]
public enum MerkmalTyp
{
    Variabel = 1,
    Attributiv = 2,
}

[JsonConverter(typeof(JsonStringEnumConverter<Buchungsart>))]
public enum Buchungsart
{
    Zugang = 1,
    Abgang = 2,
}
