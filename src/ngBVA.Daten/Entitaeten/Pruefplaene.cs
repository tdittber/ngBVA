namespace ngBVA.Daten.Entitaeten;

/// <summary>Geplante Prüfung einer Reparatur-Leistung. Gilt für die Eingangsprüfung und das Testfeld, so lange wie die Leistung.</summary>
public class LblPruefplan
{
    public int Id { get; set; }
    public int LeistungId { get; set; }
    public AufLeistung Leistung { get; set; } = null!;
    /// <summary>Eine Eingangsprüfung ist immer notwendig.</summary>
    public bool EingangspruefungKz { get; set; }
    /// <summary>Letzte Änderung in UTC, auch an Prüfschritten und Dokumenten.</summary>
    public DateTime GeaendertAm { get; set; }
    public required string GeaendertVon { get; set; }
    public List<LblPruefschritt> Schritte { get; } = [];
}

/// <summary>Einzelne Vorgabe eines Prüfplans, z.B. Spannung messen.</summary>
public class LblPruefschritt : IStammdatum
{
    public int Id { get; set; }
    public int PruefplanId { get; set; }
    public LblPruefplan Pruefplan { get; set; } = null!;
    public int Reihenfolge { get; set; }
    public required string Bezeichnung { get; set; }
    public Pruefart Art { get; set; }
    /// <summary>Was und wie zu prüfen ist.</summary>
    public string? Vorgabe { get; set; }
    /// <summary>Nur bei messenden Schritten, mindestens eine der beiden. Die Grenze selbst ist noch in Ordnung.</summary>
    public decimal? UntereGrenze { get; set; }
    public decimal? ObereGrenze { get; set; }
    /// <summary>Immer gesetzt bei messenden Schritten, sonst nie.</summary>
    public int? EinheitId { get; set; }
    public TeiEinheit? Einheit { get; set; }
    public bool AktivKz { get; set; } = true;
}
