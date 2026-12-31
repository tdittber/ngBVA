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
    public static HashSet<int> MitUntergeordneten(IReadOnlyCollection<LeistungKategorieDto> kategorien, int id)
    {
        var kinder = kategorien.ToLookup(k => k.ParentId, k => k.Id);
        var ergebnis = new HashSet<int>();
        var offen = new Stack<int>([id]);
        while (offen.TryPop(out var naechste))
            if (ergebnis.Add(naechste))
                foreach (var kind in kinder[naechste])
                    offen.Push(kind);
        return ergebnis;
    }
}
