namespace ngBVA.Web;

/// <summary>Angaben, die bis zum Neuladen der Seite erhalten bleiben. Je Browser-Fenster getrennt.</summary>
public class Sitzung
{
    /// <summary>Zuletzt beim Buchen eingegebener Name, solange es keine Anmeldung gibt.</summary>
    public string Benutzer { get; set; } = "";

    /// <summary>Für die Adresse einer Anfrage, leer ohne Namen.</summary>
    public string AlsParameter => Benutzer.Length > 0 ? $"benutzer={Uri.EscapeDataString(Benutzer)}" : "";
}
