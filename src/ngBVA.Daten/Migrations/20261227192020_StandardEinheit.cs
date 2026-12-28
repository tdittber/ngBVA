using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class StandardEinheit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StandardEinheitId",
                table: "teiMerkmal",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiMerkmal_StandardEinheitId",
                table: "teiMerkmal",
                column: "StandardEinheitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_teiMerkmal_StandardEinheit",
                table: "teiMerkmal",
                sql: "\"StandardEinheitId\" IS NULL OR \"EinheitKatalogId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_teiMerkmal_teiEinheit_StandardEinheitId",
                table: "teiMerkmal",
                column: "StandardEinheitId",
                principalTable: "teiEinheit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_teiMerkmal_teiEinheit_StandardEinheitId",
                table: "teiMerkmal");

            migrationBuilder.DropIndex(
                name: "IX_teiMerkmal_StandardEinheitId",
                table: "teiMerkmal");

            migrationBuilder.DropCheckConstraint(
                name: "CK_teiMerkmal_StandardEinheit",
                table: "teiMerkmal");

            migrationBuilder.DropColumn(
                name: "StandardEinheitId",
                table: "teiMerkmal");
        }
    }
}
