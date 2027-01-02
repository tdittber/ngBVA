using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Lebenslauf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lblKomponente",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KundeId = table.Column<int>(type: "integer", nullable: false),
                    AuftragPosId = table.Column<int>(type: "integer", nullable: true),
                    Nummer = table.Column<string>(type: "text", nullable: false),
                    Kennung = table.Column<string>(type: "text", nullable: false),
                    Seriennummer = table.Column<string>(type: "text", nullable: true),
                    ErfasstAm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KlaerungKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lblKomponente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_lblKomponente_aufAuftragPos_AuftragPosId",
                        column: x => x.AuftragPosId,
                        principalTable: "aufAuftragPos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lblKomponente_aufKunde_KundeId",
                        column: x => x.KundeId,
                        principalTable: "aufKunde",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lblVorgang",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KomponenteId = table.Column<int>(type: "integer", nullable: false),
                    AuftragPosId = table.Column<int>(type: "integer", nullable: true),
                    Vorgangsart = table.Column<int>(type: "integer", nullable: false),
                    Zeitpunkt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Benutzer = table.Column<string>(type: "text", nullable: false),
                    Beschreibung = table.Column<string>(type: "text", nullable: true),
                    Fehlerbeschreibung = table.Column<string>(type: "text", nullable: true),
                    Garantie = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lblVorgang", x => x.Id);
                    table.CheckConstraint("CK_lblVorgang_Auftrag", "\"Vorgangsart\" IN (2, 3) OR \"AuftragPosId\" IS NOT NULL");
                    table.CheckConstraint("CK_lblVorgang_Eingang", "\"Vorgangsart\" = 1 OR (\"Garantie\" IS NULL AND \"Fehlerbeschreibung\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_lblVorgang_aufAuftragPos_AuftragPosId",
                        column: x => x.AuftragPosId,
                        principalTable: "aufAuftragPos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lblVorgang_lblKomponente_KomponenteId",
                        column: x => x.KomponenteId,
                        principalTable: "lblKomponente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lblKomponente_AuftragPosId",
                table: "lblKomponente",
                column: "AuftragPosId");

            migrationBuilder.CreateIndex(
                name: "IX_lblKomponente_Kennung",
                table: "lblKomponente",
                column: "Kennung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lblKomponente_KundeId",
                table: "lblKomponente",
                column: "KundeId");

            migrationBuilder.CreateIndex(
                name: "IX_lblKomponente_Nummer",
                table: "lblKomponente",
                column: "Nummer",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lblVorgang_AuftragPosId",
                table: "lblVorgang",
                column: "AuftragPosId");

            migrationBuilder.CreateIndex(
                name: "IX_lblVorgang_KomponenteId",
                table: "lblVorgang",
                column: "KomponenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lblVorgang");

            migrationBuilder.DropTable(
                name: "lblKomponente");
        }
    }
}
