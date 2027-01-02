namespace ngBVA.Web;

/// <summary>Ordnet Datensätze mit übergeordnetem Satz für Listen und Auswahlfelder an.</summary>
public static class Baum
{
    /// <summary>Übergeordnete zuerst, darunter ihre Sätze. Fehlt der übergeordnete Satz, steht der Eintrag ganz oben.</summary>
    public static List<(T Satz, int Tiefe)> Sortieren<T>(IReadOnlyCollection<T> saetze, Func<T, int> id, Func<T, int?> parentId, Func<T, string> bezeichnung, bool absteigend = false)
    {
        var ids = saetze.Select(id).ToHashSet();
        var sortiert = saetze.OrderBy(bezeichnung, StringComparer.CurrentCultureIgnoreCase);
        var kinder = (absteigend ? sortiert.Reverse() : sortiert).ToLookup(s => parentId(s) is { } p && ids.Contains(p) ? p : 0);
        var ergebnis = new List<(T, int)>();
        Anfuegen(0, 0);
        return ergebnis;

        void Anfuegen(int parent, int tiefe)
        {
            foreach (var s in kinder[parent])
            {
                ergebnis.Add((s, tiefe));
                Anfuegen(id(s), tiefe + 1);
            }
        }
    }

    /// <summary>Der Satz selbst und alle darunter.</summary>
    public static HashSet<int> MitUntergeordneten<T>(IReadOnlyCollection<T> saetze, Func<T, int> id, Func<T, int?> parentId, int start)
    {
        var kinder = saetze.ToLookup(parentId, id);
        var ergebnis = new HashSet<int>();
        var offen = new Stack<int>([start]);
        while (offen.TryPop(out var naechste))
            if (ergebnis.Add(naechste))
                foreach (var kind in kinder[naechste])
                    offen.Push(kind);
        return ergebnis;
    }

    /// <summary>Für Auswahllisten, in denen normale Leerzeichen verschwinden.</summary>
    public static string Einruecken(string text, int tiefe) => new string('\u00A0', tiefe * 4) + text;
}
