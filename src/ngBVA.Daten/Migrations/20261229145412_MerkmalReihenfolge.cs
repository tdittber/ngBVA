using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class MerkmalReihenfolge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Reihenfolge",
                table: "teiFamilieMerkmal",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Bisher waren die Merkmale alphabetisch sortiert, dabei bleibt es zunächst.
            migrationBuilder.Sql("""
                UPDATE "teiFamilieMerkmal" fm SET "Reihenfolge" = n."Stelle"
                FROM (SELECT z."FamilieId", z."MerkmalId", row_number() OVER (PARTITION BY z."FamilieId" ORDER BY m."Bezeichnung", m."Id") AS "Stelle"
                      FROM "teiFamilieMerkmal" z JOIN "teiMerkmal" m ON m."Id" = z."MerkmalId") n
                WHERE n."FamilieId" = fm."FamilieId" AND n."MerkmalId" = fm."MerkmalId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Reihenfolge",
                table: "teiFamilieMerkmal");
        }
    }
}
