namespace ngBVA.Web;

public record FamilieKnoten(FamilieDto Familie, int Tiefe)
{
    public string Eingerueckt => Baum.Einruecken(Familie.Bezeichnung, Tiefe);
}

public static class FamilieBaum
{
    public static List<FamilieKnoten> Sortieren(IReadOnlyCollection<FamilieDto> familien, bool absteigend = false) =>
        Baum.Sortieren(familien, f => f.Id, f => f.ParentId, f => f.Bezeichnung, absteigend).ConvertAll(k => new FamilieKnoten(k.Satz, k.Tiefe));
}
