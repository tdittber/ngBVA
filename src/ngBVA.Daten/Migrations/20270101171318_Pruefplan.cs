using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Pruefplan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lblPruefplan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LeistungId = table.Column<int>(type: "integer", nullable: false),
                    EingangspruefungKz = table.Column<bool>(type: "boolean", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GeaendertVon = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lblPruefplan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_lblPruefplan_aufLeistung_LeistungId",
                        column: x => x.LeistungId,
                        principalTable: "aufLeistung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lblPruefschritt",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PruefplanId = table.Column<int>(type: "integer", nullable: false),
                    Reihenfolge = table.Column<int>(type: "integer", nullable: false),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Art = table.Column<int>(type: "integer", nullable: false),
                    Vorgabe = table.Column<string>(type: "text", nullable: true),
                    UntereGrenze = table.Column<decimal>(type: "numeric", nullable: true),
                    ObereGrenze = table.Column<decimal>(type: "numeric", nullable: true),
                    EinheitId = table.Column<int>(type: "integer", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lblPruefschritt", x => x.Id);
                    table.CheckConstraint("CK_lblPruefschritt_Art", "(\"Art\" = 1 AND num_nonnulls(\"UntereGrenze\", \"ObereGrenze\", \"EinheitId\") = 0) OR (\"Art\" = 2 AND \"EinheitId\" IS NOT NULL AND num_nonnulls(\"UntereGrenze\", \"ObereGrenze\") > 0 AND (\"UntereGrenze\" <= \"ObereGrenze\") IS NOT FALSE)");
                    table.ForeignKey(
                        name: "FK_lblPruefschritt_lblPruefplan_PruefplanId",
                        column: x => x.PruefplanId,
                        principalTable: "lblPruefplan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lblPruefschritt_teiEinheit_EinheitId",
                        column: x => x.EinheitId,
                        principalTable: "teiEinheit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lblPruefplan_LeistungId",
                table: "lblPruefplan",
                column: "LeistungId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lblPruefschritt_EinheitId",
                table: "lblPruefschritt",
                column: "EinheitId");

            migrationBuilder.CreateIndex(
                name: "IX_lblPruefschritt_PruefplanId",
                table: "lblPruefschritt",
                column: "PruefplanId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lblPruefschritt");

            migrationBuilder.DropTable(
                name: "lblPruefplan");
        }
    }
}
