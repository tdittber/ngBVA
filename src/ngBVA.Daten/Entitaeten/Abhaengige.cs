namespace ngBVA.Daten.Entitaeten;

public class TeiFamilieMerkmal
{
    public int FamilieId { get; set; }
    public TeiFamilie Familie { get; set; } = null!;
    public int MerkmalId { get; set; }
    public TeiMerkmal Merkmal { get; set; } = null!;
}

/// <summary>Konkreter Wert eines Merkmals bei einem Teil. Genau eines der drei Wertfelder ist gesetzt.</summary>
public class TeiTeilMerkmal
{
    public int TeilId { get; set; }
    public TeiTeil Teil { get; set; } = null!;
    public int MerkmalId { get; set; }
    public TeiMerkmal Merkmal { get; set; } = null!;
    public decimal? WertZahl { get; set; }
    public string? WertText { get; set; }
    public int? MerkmalWertId { get; set; }
    public TeiMerkmalWert? MerkmalWert { get; set; }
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
