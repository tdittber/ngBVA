using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ngBVA.Daten;

/// <summary>Nur für dotnet-ef. Die Verbindung kommt aus der Umgebungsvariable NGBVA_DB.</summary>
public class BvaDbContextFactory : IDesignTimeDbContextFactory<BvaDbContext>
{
    public BvaDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<BvaDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("NGBVA_DB") ?? "Host=localhost;Database=ngbva")
            .Options);
}
