using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Drucklayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "drkLayout",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Dokument = table.Column<int>(type: "integer", nullable: true),
                    KopfLinks = table.Column<string>(type: "text", nullable: true),
                    KopfMitte = table.Column<string>(type: "text", nullable: true),
                    KopfRechts = table.Column<string>(type: "text", nullable: true),
                    FussLinks = table.Column<string>(type: "text", nullable: true),
                    FussMitte = table.Column<string>(type: "text", nullable: true),
                    FussRechts = table.Column<string>(type: "text", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_drkLayout", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "drkLayout",
                columns: new[] { "Id", "AktivKz", "Bezeichnung", "Dokument", "FussLinks", "FussMitte", "FussRechts", "KopfLinks", "KopfMitte", "KopfRechts" },
                values: new object[] { 1, true, "Standard", null, null, null, "Seite {Seite} von {Seiten}", null, "{Titel}", "{Datum}" });

            migrationBuilder.CreateIndex(
                name: "IX_drkLayout_Bezeichnung",
                table: "drkLayout",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_drkLayout_Dokument",
                table: "drkLayout",
                column: "Dokument",
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "drkLayout");
        }
    }
}
