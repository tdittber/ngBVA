using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Pruefstatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Pruefstatus",
                table: "lblVorgang",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_lblVorgang_Pruefung",
                table: "lblVorgang",
                sql: "(\"Vorgangsart\" = 3) = (\"Pruefstatus\" IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_lblVorgang_Pruefung",
                table: "lblVorgang");

            migrationBuilder.DropColumn(
                name: "Pruefstatus",
                table: "lblVorgang");
        }
    }
}
