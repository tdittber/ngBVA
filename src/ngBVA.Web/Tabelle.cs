using Microsoft.AspNetCore.Components;

namespace ngBVA.Web;

/// <summary>Spalte einer Tabelle. Nach dem Wert wird sortiert, ohne eigenen Inhalt wird er auch angezeigt.</summary>
public class Spalte<T>(string titel, Func<T, object?> wert)
{
    public string Titel { get; } = titel;
    /// <summary>Bleibt gleich, wenn sich der Titel ändert, weil der Browser ihn sich merkt.</summary>
    public string Name { get; init; } = titel;
    public bool Zahl { get; init; }
    /// <summary>Lässt sich nicht ausblenden.</summary>
    public bool Fest { get; init; }
    public RenderFragment<T>? Inhalt { get; init; }

    public object? Wert(T satz) => wert(satz);

    public string? Text(T satz) => wert(satz) switch
    {
        decimal zahl => ZahlEingabe.Anzeigen(zahl),
        DateTime zeitpunkt => Zeit.Anzeigen(zeitpunkt),
        var w => w?.ToString(),
    };
}

/// <summary>Spalten einer Tabelle mit Sortierung und ausgeblendeten Spalten. Die erste Spalte ist immer sichtbar.</summary>
public class Tabelle<T>(params Spalte<T>[] spalten)
{
    private static readonly Comparer<object?> _vergleich = Comparer<object?>.Create((a, b) => a is string x && b is string y
        ? string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase)
        : Comparer<object?>.Default.Compare(a, b));

    private readonly HashSet<string> _ausgeblendet = [];

    public Spalte<T> Sortierung { get; private set; } = spalten[0];
    public bool Absteigend { get; private set; }

    public IEnumerable<Spalte<T>> Ausblendbare => spalten.Skip(1).Where(s => !s.Fest);
    public IEnumerable<Spalte<T>> Sichtbare => spalten.Where(IstSichtbar);
    public IEnumerable<string> Ausgeblendete => _ausgeblendet;

    public bool IstSichtbar(Spalte<T> spalte) => !_ausgeblendet.Contains(spalte.Name);

    public void Anzeigen(Spalte<T> spalte, bool sichtbar)
    {
        if (sichtbar)
            _ausgeblendet.Remove(spalte.Name);
        else
            _ausgeblendet.Add(spalte.Name);
    }

    /// <summary>Unbekannte Namen, z.B. von entfernten Spalten, werden übergangen.</summary>
    public void Ausblenden(IEnumerable<string> namen) => _ausgeblendet.UnionWith(namen.Intersect(Ausblendbare.Select(s => s.Name)));

    /// <summary>Dieselbe Spalte noch einmal kehrt die Richtung um.</summary>
    public void SortierenNach(Spalte<T> spalte) => (Sortierung, Absteigend) = (spalte, spalte == Sortierung && !Absteigend);

    /// <summary>Leere Werte stehen immer am Ende. Bei gleichen Werten bleibt die bisherige Reihenfolge.</summary>
    public IEnumerable<T> Ordnen(IEnumerable<T> saetze)
    {
        var leereZuletzt = saetze.OrderBy(s => Sortierung.Wert(s) is null or "");
        return Absteigend ? leereZuletzt.ThenByDescending(Sortierung.Wert, _vergleich) : leereZuletzt.ThenBy(Sortierung.Wert, _vergleich);
    }
}
