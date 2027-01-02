using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten.Dienste;

/// <summary>Alle Sätze einer Tabelle mit übergeordnetem Satz und den Abfragen, die den ganzen Baum brauchen.</summary>
internal sealed class Baum<T>(List<T> saetze) where T : class, IBaumeintrag
{
    private readonly Dictionary<int, T> _nachId = saetze.ToDictionary(s => s.Id);

    public IEnumerable<T> Alle => saetze;
    public T? Finden(int id) => _nachId.GetValueOrDefault(id);
    public T Oberster(int id) => Weg(id).First();
    /// <summary>Die Bezeichnungen von oben nach unten, z.B. Reparatur / SMT.</summary>
    public string Pfad(int id) => string.Join(" / ", Weg(id).Select(s => s.Bezeichnung));

    /// <summary>Der Satz selbst und alle darunter.</summary>
    public HashSet<int> MitUntergeordneten(int id) => [.. saetze.Where(s => Weg(s.Id).Any(w => w.Id == id)).Select(s => s.Id)];

    /// <summary>Prüft, ob der Satz unter dem übergeordneten stehen darf. Ohne Id ist er neu.</summary>
    public void EinordnungPruefen(int? id, int parentId)
    {
        if (Finden(parentId) is null)
            throw new RegelverletzungException("Der übergeordnete Eintrag ist nicht vorhanden.");
        if (id is { } selbst && Weg(parentId).Any(s => s.Id == selbst))
            throw new RegelverletzungException("Ein Eintrag kann nicht unter sich selbst eingeordnet werden.");
    }

    /// <summary>Vom obersten Satz bis zu diesem.</summary>
    public IReadOnlyCollection<T> Weg(int id)
    {
        var weg = new Stack<T>();
        for (int? naechste = id; naechste is { } n; naechste = _nachId[n].ParentId)
            weg.Push(_nachId[n]);
        return weg;
    }
}
