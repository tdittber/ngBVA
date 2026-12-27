namespace ngBVA.Daten;

/// <summary>Eine fachliche Regel der Teile-Verwaltung wurde verletzt.</summary>
public class RegelverletzungException(string meldung) : Exception(meldung);
