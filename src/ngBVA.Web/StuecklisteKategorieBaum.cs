namespace ngBVA.Web;

public record StuecklisteKategorieKnoten(StuecklisteKategorieDto Kategorie, int Tiefe)
{
    public string Eingerueckt => Baum.Einruecken(Kategorie.Bezeichnung, Tiefe);
}

public static class StuecklisteKategorieBaum
{
    public static List<StuecklisteKategorieKnoten> Sortieren(IReadOnlyCollection<StuecklisteKategorieDto> kategorien, bool absteigend = false) =>
        Baum.Sortieren(kategorien, k => k.Id, k => k.ParentId, k => k.Bezeichnung, absteigend).ConvertAll(k => new StuecklisteKategorieKnoten(k.Satz, k.Tiefe));

    /// <summary>Die Kategorie selbst und alle darunter.</summary>
    public static HashSet<int> MitUntergeordneten(IReadOnlyCollection<StuecklisteKategorieDto> kategorien, int id) =>
        Baum.MitUntergeordneten(kategorien, k => k.Id, k => k.ParentId, id);
}
