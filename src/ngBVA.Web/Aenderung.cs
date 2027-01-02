using System.Runtime.CompilerServices;

namespace ngBVA.Web;

/// <summary>
/// Erkennt, ob sich Eingaben vom gespeicherten Stand unterscheiden. Die Felder liefern ihren Wert erst beim Verlassen,
/// deshalb zählt schon das Tippen als Änderung. Ob wirklich etwas anders ist, entscheidet danach der Vergleich.
/// </summary>
public class Aenderung
{
    private ITuple? _stand;
    private bool _tippt;

    /// <summary>Merkt sich den gespeicherten Stand als Tupel aller Felder. Beim Speichern mit Enter wird das Feld nicht verlassen, das Tippen ist trotzdem erledigt.</summary>
    public void Merken(ITuple stand) => (_stand, _tippt) = (stand, false);

    public void Getippt() => _tippt = true;
    public void Verlassen() => _tippt = false;

    public bool Offen(ITuple jetzt) => _tippt || _stand is null || !Enumerable.Range(0, jetzt.Length).All(i => Gleich(jetzt[i], _stand[i]));

    /// <summary>Ein geleertes Feld ist dasselbe wie eines ohne Angabe.</summary>
    public static bool Gleich(object? a, object? b) => Equals(a is "" ? null : a, b is "" ? null : b);
}
