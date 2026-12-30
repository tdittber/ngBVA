namespace ngBVA.Daten.Entitaeten;

public class TeiFamilieMerkmal
{
    public int FamilieId { get; set; }
    public TeiFamilie Familie { get; set; } = null!;
    public int MerkmalId { get; set; }
    public TeiMerkmal Merkmal { get; set; } = null!;
    /// <summary>Stelle innerhalb der Familie, kleine zuerst.</summary>
    public int Reihenfolge { get; set; }
}

/// <summary>Konkreter Wert eines Merkmals bei einem Teil. Genau eines der drei Wertfelder ist gesetzt.</summary>
public class TeiTeilMerkmal
{
    public int TeilId { get; set; }
    public TeiTeil Teil { get; set; } = null!;
    public int MerkmalId { get; set; }
    public TeiMerkmal Merkmal { get; set; } = null!;
    /// <summary>Zahl in der gewählten Einheit, so wie sie eingegeben wurde.</summary>
    public decimal? WertZahl { get; set; }
    public int? EinheitId { get; set; }
    public TeiEinheit? Einheit { get; set; }
    public string? WertText { get; set; }
    public int? MerkmalWertId { get; set; }
    public TeiMerkmalWert? MerkmalWert { get; set; }
}

public class TeiEinheit
{
    public int Id { get; set; }
    public int KatalogId { get; set; }
    public TeiEinheitKatalog Katalog { get; set; } = null!;
    public required string Bezeichnung { get; set; }
    /// <summary>Umrechnung in die Basiseinheit des Katalogs, z.B. 0,000001 für µF bei der Basis F.</summary>
    public decimal Faktor { get; set; }
}

/// <summary>Katalogwert. Hat kein AktivKz und kann nicht gelöscht werden.</summary>
public class TeiMerkmalWert
{
    public int Id { get; set; }
    public int KatalogId { get; set; }
    public TeiMerkmalKatalog Katalog { get; set; } = null!;
    public required string Wert { get; set; }
    public List<TeiTeilMerkmal> TeilMerkmale { get; } = [];
}

public class TeiStuecklistePos
{
    public int Id { get; set; }
    public int StuecklisteId { get; set; }
    public TeiStueckliste Stueckliste { get; set; } = null!;
    public int TeilId { get; set; }
    public TeiTeil Teil { get; set; } = null!;
    public decimal Menge { get; set; }
    public string? Position { get; set; }
    /// <summary>Nur bei dieser Variante benötigt, z.B. einem bestimmten Fehlerbild. Ohne Angabe wird das Teil immer benötigt.</summary>
    public string? Variante { get; set; }
}

public class TeiLieferantTeil
{
    public int Id { get; set; }
    public int LieferantId { get; set; }
    public TeiLieferant Lieferant { get; set; } = null!;
    public int TeilId { get; set; }
    public TeiTeil Teil { get; set; } = null!;
    public string? Artikelnummer { get; set; }
    public decimal Einzelpreis { get; set; }
}
