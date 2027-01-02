using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;

namespace ngBVA.Daten;

public class BvaDbContext(DbContextOptions<BvaDbContext> options) : DbContext(options)
{
    public DbSet<TeiTeil> Teile => Set<TeiTeil>();
    public DbSet<TeiFamilie> Familien => Set<TeiFamilie>();
    public DbSet<TeiMerkmal> Merkmale => Set<TeiMerkmal>();
    public DbSet<TeiFamilieMerkmal> FamilieMerkmale => Set<TeiFamilieMerkmal>();
    public DbSet<TeiTeilMerkmal> TeilMerkmale => Set<TeiTeilMerkmal>();
    public DbSet<TeiMerkmalKatalog> MerkmalKataloge => Set<TeiMerkmalKatalog>();
    public DbSet<TeiMerkmalWert> MerkmalWerte => Set<TeiMerkmalWert>();
    public DbSet<TeiEinheitKatalog> EinheitKataloge => Set<TeiEinheitKatalog>();
    public DbSet<TeiEinheit> Einheiten => Set<TeiEinheit>();
    public DbSet<TeiLagerort> Lagerorte => Set<TeiLagerort>();
    public DbSet<TeiBuchung> Buchungen => Set<TeiBuchung>();
    public DbSet<TeiStueckliste> Stuecklisten => Set<TeiStueckliste>();
    public DbSet<TeiStuecklisteKategorie> StuecklisteKategorien => Set<TeiStuecklisteKategorie>();
    public DbSet<TeiStuecklistePos> StuecklistePositionen => Set<TeiStuecklistePos>();
    public DbSet<TeiLieferant> Lieferanten => Set<TeiLieferant>();
    public DbSet<TeiLieferantTeil> LieferantTeile => Set<TeiLieferantTeil>();
    public DbSet<DokArt> DokumentArten => Set<DokArt>();
    public DbSet<DokDokument> Dokumente => Set<DokDokument>();
    public DbSet<DokDok2Tab> DokumentZuordnungen => Set<DokDok2Tab>();
    public DbSet<DrkLayout> Drucklayouts => Set<DrkLayout>();
    public DbSet<AufLeistungKategorie> LeistungKategorien => Set<AufLeistungKategorie>();
    public DbSet<AufLeistung> Leistungen => Set<AufLeistung>();
    public DbSet<AufKunde> Kunden => Set<AufKunde>();
    public DbSet<AufAuftrag> Auftraege => Set<AufAuftrag>();
    public DbSet<AufAuftragPos> AuftragPositionen => Set<AufAuftragPos>();
    public DbSet<LblKomponente> Komponenten => Set<LblKomponente>();
    public DbSet<LblVorgang> Vorgaenge => Set<LblVorgang>();
    public DbSet<LblPruefplan> Pruefplaene => Set<LblPruefplan>();
    public DbSet<LblPruefschritt> Pruefschritte => Set<LblPruefschritt>();

    /// <summary>Aktive Dokumente eines Datensatzes, das älteste zuerst.</summary>
    public IQueryable<DokumentZeile> DokumenteZu(DokumentKlasse klasse, int key) => DokumentZuordnungen
        .Where(z => z.KlasseId == klasse && z.KlasseKey == key && z.Dokument.AktivKz).OrderBy(z => z.DokumentId)
        .Select(z => new DokumentZeile(z.DokumentId, z.Dokument.Bezeichnung, z.Dokument.Art.IstBild ? DokumentArt.Bild : DokumentArt.Pdf));

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        LoeschenPruefen();
        foreach (var (restbestand, meldung) in Deaktivierungen())
            if (restbestand.Any())
                throw new RegelverletzungException(meldung);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        LoeschenPruefen();
        foreach (var (restbestand, meldung) in Deaktivierungen())
            if (await restbestand.AnyAsync(ct))
                throw new RegelverletzungException(meldung);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void LoeschenPruefen()
    {
        var eintrag = ChangeTracker.Entries()
            .FirstOrDefault(e => e.State == EntityState.Deleted && e.Entity is (IStammdatum or TeiMerkmalWert or TeiBuchung or AufAuftrag));
        if (eintrag is not null)
            throw new RegelverletzungException($"{eintrag.Metadata.GetTableName()} kann nicht gelöscht werden.");
    }

    /// <summary>Je deaktiviertem Teil oder Lagerort eine Abfrage, die bei Restbestand Zeilen liefert.</summary>
    private List<(IQueryable<decimal> Restbestand, string Meldung)> Deaktivierungen()
    {
        var ergebnis = new List<(IQueryable<decimal>, string)>();
        foreach (var eintrag in ChangeTracker.Entries<IStammdatum>().Where(e => e.State == EntityState.Modified))
        {
            var aktiv = eintrag.Property(x => x.AktivKz);
            if (!aktiv.OriginalValue || aktiv.CurrentValue)
                continue;

            var id = eintrag.Entity.Id;
            if (eintrag.Entity is TeiTeil teil)
                ergebnis.Add((Restbestand(Buchungen.Where(b => b.TeilId == id).GroupBy(b => b.LagerortId)),
                    $"Teil '{teil.Bezeichnung}' hat noch Bestand und kann nicht deaktiviert werden."));
            else if (eintrag.Entity is TeiLagerort ort)
                ergebnis.Add((Restbestand(Buchungen.Where(b => b.LagerortId == id).GroupBy(b => b.TeilId)),
                    $"Lagerort '{ort.Bezeichnung}' hat noch Bestand und kann nicht deaktiviert werden."));
        }
        return ergebnis;

        static IQueryable<decimal> Restbestand(IQueryable<IGrouping<int, TeiBuchung>> gruppen) =>
            gruppen.Select(g => g.Sum(b => b.Buchungsart == Buchungsart.Zugang ? b.Menge : -b.Menge)).Where(summe => summe != 0);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TeiFamilieMerkmal>().HasKey(x => new { x.FamilieId, x.MerkmalId });
        modelBuilder.Entity<TeiTeilMerkmal>().HasKey(x => new { x.TeilId, x.MerkmalId });
        modelBuilder.Entity<TeiBuchung>().Property(x => x.Buchungsart).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<TeiTeil>().Property(x => x.LetzteBuchungsart).HasConversion<string>().HasMaxLength(20);

        modelBuilder.Entity<TeiTeil>().Property(x => x.MinBestand).HasPrecision(12, 3);
        modelBuilder.Entity<TeiTeil>().Property(x => x.MaxBestand).HasPrecision(12, 3);
        modelBuilder.Entity<TeiBuchung>().Property(x => x.Menge).HasPrecision(12, 3);
        modelBuilder.Entity<TeiStuecklistePos>().Property(x => x.Menge).HasPrecision(12, 3);
        modelBuilder.Entity<TeiLieferantTeil>().Property(x => x.Einzelpreis).HasPrecision(12, 4);

        modelBuilder.Entity<TeiTeil>().HasIndex(x => x.Bezeichnung).IsUnique();
        modelBuilder.Entity<TeiLagerort>().HasIndex(x => x.Bezeichnung).IsUnique();
        modelBuilder.Entity<TeiStueckliste>().HasIndex(x => x.Bezeichnung).IsUnique();

        // Zwei getrennte Beziehungen, sonst hielte EF sie für die beiden Seiten einer einzigen.
        modelBuilder.Entity<TeiTeil>().HasOne(x => x.LetzterLagerort).WithMany().HasForeignKey(x => x.LetzterLagerortId);
        modelBuilder.Entity<TeiLagerort>().HasOne(x => x.LetztesTeil).WithMany().HasForeignKey(x => x.LetztesTeilId);

        modelBuilder.Entity<TeiEinheit>().HasIndex(x => new { x.KatalogId, x.Bezeichnung }).IsUnique();
        modelBuilder.Entity<TeiEinheit>().ToTable(t => t.HasCheckConstraint("CK_teiEinheit_Faktor", "\"Faktor\" > 0"));
        modelBuilder.Entity<TeiTeilMerkmal>().ToTable(t => t.HasCheckConstraint("CK_teiTeilMerkmal_Einheit",
            "\"EinheitId\" IS NULL OR \"WertZahl\" IS NOT NULL"));
        modelBuilder.Entity<TeiTeilMerkmal>().ToTable(t => t.HasCheckConstraint("CK_teiTeilMerkmal_GenauEinWert",
            "num_nonnulls(\"WertZahl\", \"WertText\", \"MerkmalWertId\") = 1"));
        modelBuilder.Entity<TeiMerkmal>().ToTable(t => t.HasCheckConstraint("CK_teiMerkmal_Typ",
            "(\"Typ\" = 1 AND \"KatalogId\" IS NULL) OR (\"Typ\" = 2 AND \"KatalogId\" IS NOT NULL AND \"EinheitKatalogId\" IS NULL)"));
        modelBuilder.Entity<TeiMerkmal>().ToTable(t => t.HasCheckConstraint("CK_teiMerkmal_StandardEinheit",
            "\"StandardEinheitId\" IS NULL OR \"EinheitKatalogId\" IS NOT NULL"));
        modelBuilder.Entity<TeiBuchung>().ToTable(t => t.HasCheckConstraint("CK_teiBuchung_Menge", "\"Menge\" > 0"));

        modelBuilder.Entity<DokArt>().HasIndex(x => x.Bezeichnung).IsUnique();
        modelBuilder.Entity<DokArt>().HasData(
            new DokArt { Id = 1, Bezeichnung = "Datenblatt" },
            new DokArt { Id = 2, Bezeichnung = "Bild", IstBild = true });
        modelBuilder.Entity<DokDok2Tab>().HasKey(x => new { x.DokumentId, x.KlasseId, x.KlasseKey });
        modelBuilder.Entity<DokDok2Tab>().HasIndex(x => new { x.KlasseId, x.KlasseKey });

        // Je Dokument höchstens ein Layout und genau ein Standard, deshalb zählt auch die leere Angabe als gleich.
        modelBuilder.Entity<DrkLayout>().HasIndex(x => x.Dokument).IsUnique().AreNullsDistinct(false);
        modelBuilder.Entity<DrkLayout>().HasIndex(x => x.Bezeichnung).IsUnique();
        modelBuilder.Entity<DrkLayout>().HasData(new DrkLayout
        {
            Id = DrkLayout.StandardId, Bezeichnung = "Standard", KopfMitte = "{Titel}", KopfRechts = "{Datum}", FussRechts = "Seite {Seite} von {Seiten}",
        });

        // Auf der obersten Ebene ist ParentId leer, auch dort sind Bezeichnungen eindeutig.
        modelBuilder.Entity<TeiStuecklisteKategorie>().HasIndex(x => new { x.ParentId, x.Bezeichnung }).IsUnique().AreNullsDistinct(false);
        modelBuilder.Entity<AufLeistungKategorie>().HasIndex(x => new { x.ParentId, x.Bezeichnung }).IsUnique().AreNullsDistinct(false);
        modelBuilder.Entity<AufLeistungKategorie>().ToTable(t => t.HasCheckConstraint("CK_aufLeistungKategorie_Leistungsart",
            "(\"ParentId\" IS NULL) = (\"Leistungsart\" IS NOT NULL)"));
        modelBuilder.Entity<AufLeistungKategorie>().HasData(
            new AufLeistungKategorie { Id = 1, Bezeichnung = "Reparatur", Leistungsart = Leistungsart.Reparatur },
            new AufLeistungKategorie { Id = 2, Bezeichnung = "Produkt", Leistungsart = Leistungsart.Produkt },
            new AufLeistungKategorie { Id = 3, Bezeichnung = "Dienstleistung", Leistungsart = Leistungsart.Dienstleistung });
        modelBuilder.Entity<AufLeistung>().HasIndex(x => x.Bezeichnung).IsUnique();
        modelBuilder.Entity<AufLeistung>().Property(x => x.Preis).HasPrecision(12, 2);
        modelBuilder.Entity<AufLeistung>().ToTable(t => t.HasCheckConstraint("CK_aufLeistung_Preis", "\"Preis\" >= 0"));

        modelBuilder.Entity<AufKunde>().HasIndex(x => new { x.ParentId, x.Name }).IsUnique().AreNullsDistinct(false);
        modelBuilder.Entity<AufKunde>().HasIndex(x => x.Kuerzel).IsUnique();
        modelBuilder.Entity<AufKunde>().ToTable(t => t.HasCheckConstraint("CK_aufKunde_Oberster",
            "\"ParentId\" IS NOT NULL OR (\"Kuerzel\" IS NOT NULL AND \"Rechnungsverfahren\" IS NOT NULL)"));
        modelBuilder.Entity<AufAuftrag>().HasIndex(x => x.Nummer).IsUnique();
        modelBuilder.Entity<AufAuftragPos>().Property(x => x.Menge).HasPrecision(12, 3);
        modelBuilder.Entity<AufAuftragPos>().Property(x => x.Preis).HasPrecision(12, 2);
        modelBuilder.Entity<AufAuftragPos>().ToTable(t => t.HasCheckConstraint("CK_aufAuftragPos_Werte", "\"Menge\" > 0 AND \"Preis\" >= 0"));

        modelBuilder.Entity<LblKomponente>().HasIndex(x => x.Nummer).IsUnique();
        modelBuilder.Entity<LblKomponente>().HasIndex(x => x.Kennung).IsUnique();
        // 1 = Eingang, 2 = Reparatur, 3 = Prüfung, 5 = Hinweis
        modelBuilder.Entity<LblVorgang>().ToTable(t => t.HasCheckConstraint("CK_lblVorgang_Auftrag", "\"Vorgangsart\" IN (2, 3, 5) OR \"AuftragPosId\" IS NOT NULL"));
        modelBuilder.Entity<LblVorgang>().ToTable(t => t.HasCheckConstraint("CK_lblVorgang_Eingang",
            "\"Vorgangsart\" = 1 OR (\"Garantie\" IS NULL AND \"Fehlerbeschreibung\" IS NULL)"));
        modelBuilder.Entity<LblVorgang>().ToTable(t => t.HasCheckConstraint("CK_lblVorgang_Pruefung", "(\"Vorgangsart\" = 3) = (\"Pruefstatus\" IS NOT NULL)"));

        modelBuilder.Entity<LblPruefplan>().HasIndex(x => x.LeistungId).IsUnique();
        // 1 = attributiv, 2 = messend
        modelBuilder.Entity<LblPruefschritt>().ToTable(t => t.HasCheckConstraint("CK_lblPruefschritt_Art",
            "(\"Art\" = 1 AND num_nonnulls(\"UntereGrenze\", \"ObereGrenze\", \"EinheitId\") = 0) OR (\"Art\" = 2 AND \"EinheitId\" IS NOT NULL" +
            " AND num_nonnulls(\"UntereGrenze\", \"ObereGrenze\") > 0 AND (\"UntereGrenze\" <= \"ObereGrenze\") IS NOT FALSE)"));

        foreach (var typ in modelBuilder.Model.GetEntityTypes())
        {
            // Tabellennamen wie in der Anforderung: TeiTeil -> teiTeil
            var name = typ.ClrType.Name;
            typ.SetTableName(char.ToLowerInvariant(name[0]) + name[1..]);

            foreach (var fk in typ.GetForeignKeys())
                fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
