using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Leistungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "KopfErsteSeiteKz",
                table: "drkLayout",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "aufLeistungKategorie",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentId = table.Column<int>(type: "integer", nullable: true),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Leistungsart = table.Column<int>(type: "integer", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aufLeistungKategorie", x => x.Id);
                    table.CheckConstraint("CK_aufLeistungKategorie_Leistungsart", "(\"ParentId\" IS NULL) = (\"Leistungsart\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_aufLeistungKategorie_aufLeistungKategorie_ParentId",
                        column: x => x.ParentId,
                        principalTable: "aufLeistungKategorie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "aufLeistung",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KategorieId = table.Column<int>(type: "integer", nullable: false),
                    StuecklisteId = table.Column<int>(type: "integer", nullable: true),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Rechnungstext = table.Column<string>(type: "text", nullable: true),
                    Lieferscheintext = table.Column<string>(type: "text", nullable: true),
                    ReparaturText = table.Column<string>(type: "text", nullable: true),
                    Preis = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Reihenfolge = table.Column<int>(type: "integer", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aufLeistung", x => x.Id);
                    table.CheckConstraint("CK_aufLeistung_Preis", "\"Preis\" >= 0");
                    table.ForeignKey(
                        name: "FK_aufLeistung_aufLeistungKategorie_KategorieId",
                        column: x => x.KategorieId,
                        principalTable: "aufLeistungKategorie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_aufLeistung_teiStueckliste_StuecklisteId",
                        column: x => x.StuecklisteId,
                        principalTable: "teiStueckliste",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "aufLeistungKategorie",
                columns: new[] { "Id", "AktivKz", "Bezeichnung", "Leistungsart", "ParentId" },
                values: new object[,]
                {
                    { 1, true, "Reparatur", 1, null },
                    { 2, true, "Produkt", 2, null },
                    { 3, true, "Dienstleistung", 3, null }
                });

            migrationBuilder.UpdateData(
                table: "drkLayout",
                keyColumn: "Id",
                keyValue: 1,
                column: "KopfErsteSeiteKz",
                value: false);

            migrationBuilder.CreateIndex(
                name: "IX_aufLeistung_Bezeichnung",
                table: "aufLeistung",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_aufLeistung_KategorieId",
                table: "aufLeistung",
                column: "KategorieId");

            migrationBuilder.CreateIndex(
                name: "IX_aufLeistung_StuecklisteId",
                table: "aufLeistung",
                column: "StuecklisteId");

            migrationBuilder.CreateIndex(
                name: "IX_aufLeistungKategorie_ParentId_Bezeichnung",
                table: "aufLeistungKategorie",
                columns: new[] { "ParentId", "Bezeichnung" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aufLeistung");

            migrationBuilder.DropTable(
                name: "aufLeistungKategorie");

            migrationBuilder.DropColumn(
                name: "KopfErsteSeiteKz",
                table: "drkLayout");
        }
    }
}
