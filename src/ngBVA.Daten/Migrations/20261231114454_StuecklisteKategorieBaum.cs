using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class StuecklisteKategorieBaum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_teiStuecklisteKategorie_Bezeichnung",
                table: "teiStuecklisteKategorie");

            migrationBuilder.AddColumn<int>(
                name: "ParentId",
                table: "teiStuecklisteKategorie",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiStuecklisteKategorie_ParentId_Bezeichnung",
                table: "teiStuecklisteKategorie",
                columns: new[] { "ParentId", "Bezeichnung" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "FK_teiStuecklisteKategorie_teiStuecklisteKategorie_ParentId",
                table: "teiStuecklisteKategorie",
                column: "ParentId",
                principalTable: "teiStuecklisteKategorie",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_teiStuecklisteKategorie_teiStuecklisteKategorie_ParentId",
                table: "teiStuecklisteKategorie");

            migrationBuilder.DropIndex(
                name: "IX_teiStuecklisteKategorie_ParentId_Bezeichnung",
                table: "teiStuecklisteKategorie");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "teiStuecklisteKategorie");

            migrationBuilder.CreateIndex(
                name: "IX_teiStuecklisteKategorie_Bezeichnung",
                table: "teiStuecklisteKategorie",
                column: "Bezeichnung",
                unique: true);
        }
    }
}
