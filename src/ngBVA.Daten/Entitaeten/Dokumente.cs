namespace ngBVA.Daten.Entitaeten;

/// <summary>Art eines Dokuments, z.B. Datenblatt oder Bild.</summary>
public class DokArt : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    /// <summary>Bilder werden direkt angezeigt, alles andere ist ein PDF.</summary>
    public bool IstBild { get; set; }
    public bool AktivKz { get; set; } = true;
}

/// <summary>Verweis auf eine Datei in der Dokumentenablage.</summary>
public class DokDokument : IStammdatum
{
    public int Id { get; set; }
    public int ArtId { get; set; }
    public DokArt Art { get; set; } = null!;
    public required string Bezeichnung { get; set; }
    /// <summary>Relativ zur Dokumentenablage, z.B. Dokument/0f3c….pdf.</summary>
    public required string DokPfad { get; set; }
    public DateTime Zeitstempel { get; set; }
    public string? Benutzer { get; set; }
    public bool AktivKz { get; set; } = true;
    public List<DokDok2Tab> Zuordnungen { get; } = [];
}

/// <summary>Tabelle, auf die sich eine Zuordnung bezieht. Die Werte stehen in der Datenbank.</summary>
public enum DokumentKlasse
{
    Teil = 0,
    /// <summary>Logo eines Drucklayouts.</summary>
    Drucklayout = 1,
    /// <summary>Z.B. die Bestellung des Kunden.</summary>
    Auftrag = 2,
    /// <summary>Vorgang eines Lebenslaufs, z.B. ein Bild der Platine.</summary>
    Vorgang = 3,
    /// <summary>Z.B. eine Arbeitsanweisung.</summary>
    Pruefschritt = 4,
    // 5 ist für ausgestellte Belege vorgesehen.
    Pruefplan = 6,
}

/// <summary>Ordnet ein Dokument einem Datensatz einer beliebigen Tabelle zu.</summary>
public class DokDok2Tab
{
    public int DokumentId { get; set; }
    public DokDokument Dokument { get; set; } = null!;
    public DokumentKlasse KlasseId { get; set; }
    /// <summary>Id des Datensatzes in der Tabelle der Klasse.</summary>
    public int KlasseKey { get; set; }
}
