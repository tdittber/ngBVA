using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class StuecklisteVariante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Variante",
                table: "teiStuecklistePos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "teiStueckliste",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KategorieId",
                table: "teiStueckliste",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "teiStuecklisteKategorie",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiStuecklisteKategorie", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_teiStueckliste_KategorieId",
                table: "teiStueckliste",
                column: "KategorieId");

            migrationBuilder.CreateIndex(
                name: "IX_teiStuecklisteKategorie_Bezeichnung",
                table: "teiStuecklisteKategorie",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_teiStueckliste_teiStuecklisteKategorie_KategorieId",
                table: "teiStueckliste",
                column: "KategorieId",
                principalTable: "teiStuecklisteKategorie",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Zeitpunkt der letzten Änderung, auch wenn sich nur eine Position ändert. Bei vorhandenen Stücklisten ist er unbekannt.
            migrationBuilder.Sql("""
                CREATE FUNCTION "teiStueckliste_GeaendertAm"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    NEW."GeaendertAm" = now();
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER "teiStueckliste_GeaendertAm" BEFORE INSERT OR UPDATE ON "teiStueckliste"
                FOR EACH ROW EXECUTE FUNCTION "teiStueckliste_GeaendertAm"();

                CREATE FUNCTION "teiStuecklistePos_GeaendertAm"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE "teiStueckliste" SET "GeaendertAm" = now() WHERE "Id" IN (OLD."StuecklisteId", NEW."StuecklisteId");
                    RETURN NULL;
                END;
                $$;

                CREATE TRIGGER "teiStuecklistePos_GeaendertAm" AFTER INSERT OR UPDATE OR DELETE ON "teiStuecklistePos"
                FOR EACH ROW EXECUTE FUNCTION "teiStuecklistePos_GeaendertAm"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "teiStuecklistePos_GeaendertAm" ON "teiStuecklistePos";
                DROP FUNCTION "teiStuecklistePos_GeaendertAm"();
                DROP TRIGGER "teiStueckliste_GeaendertAm" ON "teiStueckliste";
                DROP FUNCTION "teiStueckliste_GeaendertAm"();
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_teiStueckliste_teiStuecklisteKategorie_KategorieId",
                table: "teiStueckliste");

            migrationBuilder.DropTable(
                name: "teiStuecklisteKategorie");

            migrationBuilder.DropIndex(
                name: "IX_teiStueckliste_KategorieId",
                table: "teiStueckliste");

            migrationBuilder.DropColumn(
                name: "Variante",
                table: "teiStuecklistePos");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "teiStueckliste");

            migrationBuilder.DropColumn(
                name: "KategorieId",
                table: "teiStueckliste");
        }
    }
}
