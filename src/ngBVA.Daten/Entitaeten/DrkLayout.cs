namespace ngBVA.Daten.Entitaeten;

/// <summary>Kopf und Fuß gedruckter Dokumente. Das Logo liegt in der Dokumentenablage.</summary>
public class DrkLayout : IStammdatum
{
    /// <summary>Der Standard wird mit der Datenbank angelegt.</summary>
    public const int StandardId = 1;

    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    /// <summary>Leer beim Standard, der für alle Dokumente ohne eigenes Layout gilt.</summary>
    public DruckDokument? Dokument { get; set; }
    /// <summary>Der Kopf steht als Briefkopf mit großem Logo nur auf der ersten Seite.</summary>
    public bool KopfErsteSeiteKz { get; set; }
    public string? KopfLinks { get; set; }
    public string? KopfMitte { get; set; }
    public string? KopfRechts { get; set; }
    public string? FussLinks { get; set; }
    public string? FussMitte { get; set; }
    public string? FussRechts { get; set; }
    public bool AktivKz { get; set; } = true;
}
