namespace ngBVA.Daten.Entitaeten;

/// <summary>Baum zur Gliederung der Leistungen, z.B. Reparatur mit SMT darunter.</summary>
public class AufLeistungKategorie : IBaumeintrag
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public AufLeistungKategorie? Parent { get; set; }
    public required string Bezeichnung { get; set; }
    /// <summary>Nur auf der obersten Ebene gesetzt, darunter wird sie geerbt.</summary>
    public Leistungsart? Leistungsart { get; set; }
    public bool AktivKz { get; set; } = true;
}

/// <summary>Angebotene Leistung mit Nettopreis, Grundlage der Preisliste.</summary>
public class AufLeistung : IStammdatum
{
    public int Id { get; set; }
    public int KategorieId { get; set; }
    public AufLeistungKategorie Kategorie { get; set; } = null!;
    public int? StuecklisteId { get; set; }
    public TeiStueckliste? Stueckliste { get; set; }
    public required string Bezeichnung { get; set; }
    /// <summary>Leer bedeutet, dass die Bezeichnung gilt, ebenso beim Lieferscheintext.</summary>
    public string? Rechnungstext { get; set; }
    public string? Lieferscheintext { get; set; }
    /// <summary>Beschreibung auf der Preisliste.</summary>
    public string? ReparaturText { get; set; }
    public decimal Preis { get; set; }
    /// <summary>Platz auf der Preisliste. Ohne Angabe am Ende.</summary>
    public int? Reihenfolge { get; set; }
    /// <summary>Für die Kennung der Komponenten, nur bei Reparatur. Mehrere Leistungen dürfen dasselbe haben.</summary>
    public string? Kuerzel { get; set; }
    public bool AktivKz { get; set; } = true;
}
