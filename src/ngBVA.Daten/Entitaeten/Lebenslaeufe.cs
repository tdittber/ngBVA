namespace ngBVA.Daten.Entitaeten;

/// <summary>Einzelnes Gerät mit eindeutiger Nummer. Seine Vorgänge sind der Lebenslauf.</summary>
public class LblKomponente
{
    public int Id { get; set; }
    public int KundeId { get; set; }
    public AufKunde Kunde { get; set; } = null!;
    /// <summary>Nur gesetzt, solange die Komponente bei uns ist.</summary>
    public int? AuftragPosId { get; set; }
    public AufAuftragPos? AuftragPos { get; set; }
    /// <summary>Jahr, Monat, Tag und laufende Nummer, z.B. 20270101001.</summary>
    public required string Nummer { get; set; }
    /// <summary>Steht auf dem Etikett und ändert sich nie, auch wenn sich ein Kürzel ändert.</summary>
    public required string Kennung { get; set; }
    public string? Seriennummer { get; set; }
    public DateTime ErfasstAm { get; set; }
    /// <summary>Eine Rückfrage beim Kunden ist offen.</summary>
    public bool KlaerungKz { get; set; }
    public List<LblVorgang> Vorgaenge { get; } = [];
}

/// <summary>Eintrag im Lebenslauf einer Komponente.</summary>
public class LblVorgang
{
    public int Id { get; set; }
    public int KomponenteId { get; set; }
    public LblKomponente Komponente { get; set; } = null!;
    /// <summary>Immer gesetzt bei Eingang und Versand.</summary>
    public int? AuftragPosId { get; set; }
    public AufAuftragPos? AuftragPos { get; set; }
    public Vorgangsart Vorgangsart { get; set; }
    /// <summary>Zeitpunkt in UTC.</summary>
    public DateTime Zeitpunkt { get; set; }
    public required string Benutzer { get; set; }
    public string? Beschreibung { get; set; }
    /// <summary>Angabe des Kunden, nur beim Eingang.</summary>
    public string? Fehlerbeschreibung { get; set; }
    /// <summary>Nur beim Eingang einer Komponente, die schon einmal bei uns war.</summary>
    public Garantie? Garantie { get; set; }
    /// <summary>Immer gesetzt bei einer Prüfung, sonst nie.</summary>
    public Pruefstatus? Pruefstatus { get; set; }
}
