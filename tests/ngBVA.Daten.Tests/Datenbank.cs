using Microsoft.EntityFrameworkCore;
using ngBVA.Daten.Entitaeten;
using Testcontainers.PostgreSql;

namespace ngBVA.Daten.Tests;

/// <summary>Ein PostgreSQL-Container für alle Tests. Das Schema entsteht über die echte Migration.</summary>
public class Datenbank : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = Neu();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public BvaDbContext Neu(string? datenbank = null)
    {
        var verbindung = new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString());
        verbindung.Database = datenbank ?? verbindung.Database;
        return new(new DbContextOptionsBuilder<BvaDbContext>().UseNpgsql(verbindung.ConnectionString).Options);
    }
}

[CollectionDefinition("Datenbank")]
public class DatenbankCollection : ICollectionFixture<Datenbank>;

/// <summary>Testdaten mit eindeutigen Bezeichnungen, weil sich alle Tests eine Datenbank teilen.</summary>
public static class Testdaten
{
    public static string Name(string praefix) => $"{praefix}-{Guid.NewGuid():N}";

    public static TeiFamilie Familie(TeiFamilie? parent = null) => new() { Bezeichnung = Name("Familie"), Parent = parent };
    public static TeiTeil Teil(TeiFamilie? familie = null) => new() { Bezeichnung = Name("Teil"), Familie = familie ?? Familie() };
    public static TeiLagerort Lagerort() => new() { Bezeichnung = Name("Lagerort") };
    public static TeiMerkmal Variabel(TeiEinheitKatalog? einheiten = null) =>
        new() { Bezeichnung = Name("Merkmal"), Typ = MerkmalTyp.Variabel, EinheitKatalog = einheiten };
    public static TeiEinheitKatalog Farad()
    {
        var katalog = new TeiEinheitKatalog { Bezeichnung = Name("Kapazität") };
        katalog.Einheiten.AddRange([new() { Bezeichnung = "nF", Faktor = 0.000000001m }, new() { Bezeichnung = "µF", Faktor = 0.000001m }]);
        return katalog;
    }
    public static TeiMerkmalKatalog Katalog(params string[] werte)
    {
        var katalog = new TeiMerkmalKatalog { Bezeichnung = Name("Katalog") };
        katalog.Werte.AddRange(werte.Select(w => new TeiMerkmalWert { Wert = w }));
        return katalog;
    }
    public static TeiMerkmal Attributiv(TeiMerkmalKatalog katalog) =>
        new() { Bezeichnung = Name("Merkmal"), Typ = MerkmalTyp.Attributiv, Katalog = katalog };
}
