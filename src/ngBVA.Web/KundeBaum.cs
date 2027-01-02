namespace ngBVA.Web;

public record KundeKnoten(KundeDto Kunde, int Tiefe)
{
    public string Eingerueckt => Baum.Einruecken(Kunde.Anzeigename, Tiefe);
}

public static class KundeBaum
{
    public static List<KundeKnoten> Sortieren(IReadOnlyCollection<KundeDto> kunden, bool absteigend = false) =>
        Baum.Sortieren(kunden, k => k.Id, k => k.ParentId, k => k.Name, absteigend).ConvertAll(k => new KundeKnoten(k.Satz, k.Tiefe));
}
