namespace ngBVA.Web;

public record FamilieKnoten(FamilieDto Familie, int Tiefe)
{
    /// <summary>Eingerückt für Auswahllisten, in denen normale Leerzeichen verschwinden.</summary>
    public string Eingerueckt => new string('\u00A0', Tiefe * 4) + Familie.Bezeichnung;
}

public static class FamilieBaum
{
    /// <summary>Übergeordnete zuerst, darunter eingerückt ihre Familien. Fehlt die übergeordnete Familie, steht der Eintrag ganz oben.</summary>
    public static List<FamilieKnoten> Sortieren(IReadOnlyCollection<FamilieDto> familien)
    {
        var ids = familien.Select(f => f.Id).ToHashSet();
        var kinder = familien.OrderBy(f => f.Bezeichnung, StringComparer.CurrentCultureIgnoreCase)
            .ToLookup(f => f.ParentId is { } p && ids.Contains(p) ? p : 0);
        var ergebnis = new List<FamilieKnoten>();
        Anfuegen(0, 0);
        return ergebnis;

        void Anfuegen(int parent, int tiefe)
        {
            foreach (var f in kinder[parent])
            {
                ergebnis.Add(new(f, tiefe));
                Anfuegen(f.Id, tiefe + 1);
            }
        }
    }
}
