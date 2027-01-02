namespace ngBVA.Daten.Entitaeten;

/// <summary>Eigenständige Stammdaten: werden deaktiviert statt gelöscht.</summary>
public interface IStammdatum
{
    int Id { get; }
    bool AktivKz { get; set; }
}

/// <summary>Stammdatum, das mit seinesgleichen einen Baum bildet.</summary>
public interface IBaumeintrag : IStammdatum
{
    int? ParentId { get; }
    string Bezeichnung { get; }
}

public class TeiTeil : IStammdatum
{
    public int Id { get; set; }
    public int FamilieId { get; set; }
    public TeiFamilie Familie { get; set; } = null!;
    public required string Bezeichnung { get; set; }
    public string? Beschreibung { get; set; }
    public decimal MinBestand { get; set; }
    public decimal MaxBestand { get; set; }
    public bool AktivKz { get; set; } = true;
    /// <summary>Zeitpunkt der letzten Buchung in UTC. Wird nur vom Trigger auf teiBuchung geschrieben, ebenso Lagerort und Buchungsart.</summary>
    public DateTime? LetzteBuchungAm { get; set; }
    public int? LetzterLagerortId { get; set; }
    public TeiLagerort? LetzterLagerort { get; set; }
    public Buchungsart? LetzteBuchungsart { get; set; }
    public List<TeiTeilMerkmal> Merkmale { get; } = [];
    public List<TeiLieferantTeil> LieferantTeile { get; } = [];
}

public class TeiFamilie : IStammdatum
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public TeiFamilie? Parent { get; set; }
    public required string Bezeichnung { get; set; }
    public bool AktivKz { get; set; } = true;
    public List<TeiFamilieMerkmal> Merkmale { get; } = [];
}

public class TeiMerkmal : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    public MerkmalTyp Typ { get; set; }
    /// <summary>Nur bei variablen Merkmalen: Auswahl der Einheiten, die beim Teil möglich sind.</summary>
    public int? EinheitKatalogId { get; set; }
    public TeiEinheitKatalog? EinheitKatalog { get; set; }
    /// <summary>Beim Teil vorausgewählte Einheit aus dem Einheiten-Katalog.</summary>
    public int? StandardEinheitId { get; set; }
    public TeiEinheit? StandardEinheit { get; set; }
    /// <summary>Nur bei attributiven Merkmalen.</summary>
    public int? KatalogId { get; set; }
    public TeiMerkmalKatalog? Katalog { get; set; }
    public bool AktivKz { get; set; } = true;
}

public class TeiMerkmalKatalog : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    public bool AktivKz { get; set; } = true;
    public List<TeiMerkmalWert> Werte { get; } = [];
}

/// <summary>Einheiten einer Größe, z.B. pF, nF und µF für die Kapazität.</summary>
public class TeiEinheitKatalog : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    public bool AktivKz { get; set; } = true;
    public List<TeiEinheit> Einheiten { get; } = [];
}

public class TeiLagerort : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    public bool AktivKz { get; set; } = true;
    /// <summary>Zeitpunkt der letzten Buchung in UTC. Wird nur vom Trigger auf teiBuchung geschrieben, ebenso das Teil.</summary>
    public DateTime? LetzteBuchungAm { get; set; }
    public int? LetztesTeilId { get; set; }
    public TeiTeil? LetztesTeil { get; set; }
}

public class TeiStueckliste : IStammdatum
{
    public int Id { get; set; }
    public required string Bezeichnung { get; set; }
    public string? Beschreibung { get; set; }
    public int? KategorieId { get; set; }
    public TeiStuecklisteKategorie? Kategorie { get; set; }
    /// <summary>Letzte Änderung an der Stückliste oder ihren Positionen in UTC. Wird nur von Triggern geschrieben.</summary>
    public DateTime? GeaendertAm { get; set; }
    public bool AktivKz { get; set; } = true;
    public List<TeiStuecklistePos> Positionen { get; } = [];
}

/// <summary>Baum zum Filtern der Stücklisten, z.B. Reparatur mit SMT darunter.</summary>
public class TeiStuecklisteKategorie : IBaumeintrag
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public TeiStuecklisteKategorie? Parent { get; set; }
    public required string Bezeichnung { get; set; }
    public bool AktivKz { get; set; } = true;
}

public class TeiLieferant : IStammdatum
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Kontaktdaten { get; set; }
    public bool AktivKz { get; set; } = true;
}
