using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Hinweis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_lblVorgang_Auftrag",
                table: "lblVorgang");

            migrationBuilder.AddCheckConstraint(
                name: "CK_lblVorgang_Auftrag",
                table: "lblVorgang",
                sql: "\"Vorgangsart\" IN (2, 3, 5) OR \"AuftragPosId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_lblVorgang_Auftrag",
                table: "lblVorgang");

            migrationBuilder.AddCheckConstraint(
                name: "CK_lblVorgang_Auftrag",
                table: "lblVorgang",
                sql: "\"Vorgangsart\" IN (2, 3) OR \"AuftragPosId\" IS NOT NULL");
        }
    }
}
