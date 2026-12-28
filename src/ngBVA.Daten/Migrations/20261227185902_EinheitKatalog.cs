using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class EinheitKatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_teiMerkmal_Typ",
                table: "teiMerkmal");

            migrationBuilder.AddColumn<int>(
                name: "EinheitId",
                table: "teiTeilMerkmal",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EinheitKatalogId",
                table: "teiMerkmal",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "teiEinheitKatalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiEinheitKatalog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "teiEinheit",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KatalogId = table.Column<int>(type: "integer", nullable: false),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Faktor = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiEinheit", x => x.Id);
                    table.CheckConstraint("CK_teiEinheit_Faktor", "\"Faktor\" > 0");
                    table.ForeignKey(
                        name: "FK_teiEinheit_teiEinheitKatalog_KatalogId",
                        column: x => x.KatalogId,
                        principalTable: "teiEinheitKatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Bisher feste Einheiten bleiben erhalten: je Einheit ein Katalog mit genau dieser Einheit.
            migrationBuilder.Sql("""
                INSERT INTO "teiEinheitKatalog" ("Bezeichnung", "AktivKz")
                    SELECT DISTINCT "Einheit", true FROM "teiMerkmal" WHERE "Einheit" IS NOT NULL;
                INSERT INTO "teiEinheit" ("KatalogId", "Bezeichnung", "Faktor")
                    SELECT "Id", "Bezeichnung", 1 FROM "teiEinheitKatalog";
                UPDATE "teiMerkmal" m SET "EinheitKatalogId" = k."Id"
                    FROM "teiEinheitKatalog" k WHERE k."Bezeichnung" = m."Einheit";
                UPDATE "teiTeilMerkmal" t SET "EinheitId" = e."Id"
                    FROM "teiMerkmal" m JOIN "teiEinheit" e ON e."KatalogId" = m."EinheitKatalogId"
                    WHERE m."Id" = t."MerkmalId" AND t."WertZahl" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "Einheit",
                table: "teiMerkmal");

            migrationBuilder.CreateIndex(
                name: "IX_teiTeilMerkmal_EinheitId",
                table: "teiTeilMerkmal",
                column: "EinheitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_teiTeilMerkmal_Einheit",
                table: "teiTeilMerkmal",
                sql: "\"EinheitId\" IS NULL OR \"WertZahl\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_teiMerkmal_EinheitKatalogId",
                table: "teiMerkmal",
                column: "EinheitKatalogId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_teiMerkmal_Typ",
                table: "teiMerkmal",
                sql: "(\"Typ\" = 1 AND \"KatalogId\" IS NULL) OR (\"Typ\" = 2 AND \"KatalogId\" IS NOT NULL AND \"EinheitKatalogId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_teiEinheit_KatalogId_Bezeichnung",
                table: "teiEinheit",
                columns: new[] { "KatalogId", "Bezeichnung" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_teiMerkmal_teiEinheitKatalog_EinheitKatalogId",
                table: "teiMerkmal",
                column: "EinheitKatalogId",
                principalTable: "teiEinheitKatalog",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_teiTeilMerkmal_teiEinheit_EinheitId",
                table: "teiTeilMerkmal",
                column: "EinheitId",
                principalTable: "teiEinheit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_teiMerkmal_teiEinheitKatalog_EinheitKatalogId",
                table: "teiMerkmal");

            migrationBuilder.DropForeignKey(
                name: "FK_teiTeilMerkmal_teiEinheit_EinheitId",
                table: "teiTeilMerkmal");

            migrationBuilder.DropTable(
                name: "teiEinheit");

            migrationBuilder.DropTable(
                name: "teiEinheitKatalog");

            migrationBuilder.DropIndex(
                name: "IX_teiTeilMerkmal_EinheitId",
                table: "teiTeilMerkmal");

            migrationBuilder.DropCheckConstraint(
                name: "CK_teiTeilMerkmal_Einheit",
                table: "teiTeilMerkmal");

            migrationBuilder.DropIndex(
                name: "IX_teiMerkmal_EinheitKatalogId",
                table: "teiMerkmal");

            migrationBuilder.DropCheckConstraint(
                name: "CK_teiMerkmal_Typ",
                table: "teiMerkmal");

            migrationBuilder.DropColumn(
                name: "EinheitId",
                table: "teiTeilMerkmal");

            migrationBuilder.DropColumn(
                name: "EinheitKatalogId",
                table: "teiMerkmal");

            migrationBuilder.AddColumn<string>(
                name: "Einheit",
                table: "teiMerkmal",
                type: "text",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_teiMerkmal_Typ",
                table: "teiMerkmal",
                sql: "(\"Typ\" = 1 AND \"KatalogId\" IS NULL) OR (\"Typ\" = 2 AND \"KatalogId\" IS NOT NULL AND \"Einheit\" IS NULL)");
        }
    }
}
