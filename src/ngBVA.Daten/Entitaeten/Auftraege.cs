namespace ngBVA.Daten.Entitaeten;

/// <summary>Auftraggeber oder einer seiner Standorte. Leere Angaben eines Standorts kommen vom übergeordneten Kunden.</summary>
public class AufKunde : IBaumeintrag
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public AufKunde? Parent { get; set; }
    /// <summary>Ohne den Namen des übergeordneten Kunden.</summary>
    public required string Name { get; set; }
    /// <summary>Buchstaben für die Kennung der Komponenten.</summary>
    public string? Kuerzel { get; set; }
    public string? Ansprechpartner { get; set; }
    public string? Rechnungsanschrift { get; set; }
    public string? Lieferanschrift { get; set; }
    public Rechnungsverfahren? Rechnungsverfahren { get; set; }
    public string? RechnungEmail { get; set; }
    public string? UstId { get; set; }
    /// <summary>Unsere Nummer beim Kunden.</summary>
    public string? LieferantenNr { get; set; }
    public string? Anmerkung { get; set; }
    public bool AktivKz { get; set; } = true;

    string IBaumeintrag.Bezeichnung => Name;
}

/// <summary>Vorgang eines Kunden, vom Angebot oder Auftragseingang bis zur Rechnung.</summary>
public class AufAuftrag
{
    public int Id { get; set; }
    public int Nummer { get; set; }
    public int KundeId { get; set; }
    public AufKunde Kunde { get; set; } = null!;
    public AuftragStatus Status { get; set; }
    /// <summary>Zeitpunkt des letzten Statuswechsels in UTC.</summary>
    public DateTime StatusSeit { get; set; }
    public DateOnly Anlagedatum { get; set; }
    public DateOnly? Auftragseingang { get; set; }
    public string? KundenAuftragNr { get; set; }
    public string? Bemerkung { get; set; }
    public List<AufAuftragPos> Positionen { get; } = [];
}

public class AufAuftragPos
{
    public int Id { get; set; }
    public int AuftragId { get; set; }
    public AufAuftrag Auftrag { get; set; } = null!;
    public int LeistungId { get; set; }
    public AufLeistung Leistung { get; set; } = null!;
    public int Reihenfolge { get; set; }
    public decimal Menge { get; set; }
    /// <summary>Netto, beim Anlegen aus der Leistung übernommen.</summary>
    public decimal Preis { get; set; }
    /// <summary>Position in der Bestellung des Kunden.</summary>
    public string? KundenPosition { get; set; }
    public bool ErledigtKz { get; set; }
}
