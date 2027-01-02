namespace ngBVA.Web;

public record LeistungKategorieKnoten(LeistungKategorieDto Kategorie, int Tiefe)
{
    public string Eingerueckt => Baum.Einruecken(Kategorie.Bezeichnung, Tiefe);
}

public static class LeistungKategorieBaum
{
    public static List<LeistungKategorieKnoten> Sortieren(IReadOnlyCollection<LeistungKategorieDto> kategorien, bool absteigend = false) =>
        Baum.Sortieren(kategorien, k => k.Id, k => k.ParentId, k => k.Bezeichnung, absteigend).ConvertAll(k => new LeistungKategorieKnoten(k.Satz, k.Tiefe));

    /// <summary>Die Kategorie selbst und alle darunter.</summary>
    public static HashSet<int> MitUntergeordneten(IReadOnlyCollection<LeistungKategorieDto> kategorien, int id) =>
        Baum.MitUntergeordneten(kategorien, k => k.Id, k => k.ParentId, id);
}
