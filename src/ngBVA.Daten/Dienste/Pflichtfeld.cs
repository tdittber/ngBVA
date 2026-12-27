namespace ngBVA.Daten.Dienste;

public static class Pflichtfeld
{
    /// <summary>Liefert den getrimmten Text oder meldet eine Regelverletzung, wenn er leer ist.</summary>
    public static string Pruefen(string? wert, string feld) =>
        string.IsNullOrWhiteSpace(wert) ? throw new RegelverletzungException($"{feld} darf nicht leer sein.") : wert.Trim();
}
