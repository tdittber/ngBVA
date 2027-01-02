using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class KundenUndAuftraege : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aufKunde",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentId = table.Column<int>(type: "integer", nullable: true),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Kuerzel = table.Column<string>(type: "text", nullable: true),
                    Ansprechpartner = table.Column<string>(type: "text", nullable: true),
                    Rechnungsanschrift = table.Column<string>(type: "text", nullable: true),
                    Lieferanschrift = table.Column<string>(type: "text", nullable: true),
                    Rechnungsverfahren = table.Column<int>(type: "integer", nullable: true),
                    RechnungEmail = table.Column<string>(type: "text", nullable: true),
                    UstId = table.Column<string>(type: "text", nullable: true),
                    LieferantenNr = table.Column<string>(type: "text", nullable: true),
                    Anmerkung = table.Column<string>(type: "text", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aufKunde", x => x.Id);
                    table.CheckConstraint("CK_aufKunde_Oberster", "\"ParentId\" IS NOT NULL OR (\"Kuerzel\" IS NOT NULL AND \"Rechnungsverfahren\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_aufKunde_aufKunde_ParentId",
                        column: x => x.ParentId,
                        principalTable: "aufKunde",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "aufAuftrag",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nummer = table.Column<int>(type: "integer", nullable: false),
                    KundeId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StatusSeit = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Anlagedatum = table.Column<DateOnly>(type: "date", nullable: false),
                    Auftragseingang = table.Column<DateOnly>(type: "date", nullable: true),
                    KundenAuftragNr = table.Column<string>(type: "text", nullable: true),
                    Bemerkung = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aufAuftrag", x => x.Id);
                    table.ForeignKey(
                        name: "FK_aufAuftrag_aufKunde_KundeId",
                        column: x => x.KundeId,
                        principalTable: "aufKunde",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "aufAuftragPos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AuftragId = table.Column<int>(type: "integer", nullable: false),
                    LeistungId = table.Column<int>(type: "integer", nullable: false),
                    Reihenfolge = table.Column<int>(type: "integer", nullable: false),
                    Menge = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Preis = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    KundenPosition = table.Column<string>(type: "text", nullable: true),
                    ErledigtKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aufAuftragPos", x => x.Id);
                    table.CheckConstraint("CK_aufAuftragPos_Werte", "\"Menge\" > 0 AND \"Preis\" >= 0");
                    table.ForeignKey(
                        name: "FK_aufAuftragPos_aufAuftrag_AuftragId",
                        column: x => x.AuftragId,
                        principalTable: "aufAuftrag",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_aufAuftragPos_aufLeistung_LeistungId",
                        column: x => x.LeistungId,
                        principalTable: "aufLeistung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_aufAuftrag_KundeId",
                table: "aufAuftrag",
                column: "KundeId");

            migrationBuilder.CreateIndex(
                name: "IX_aufAuftrag_Nummer",
                table: "aufAuftrag",
                column: "Nummer",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_aufAuftragPos_AuftragId",
                table: "aufAuftragPos",
                column: "AuftragId");

            migrationBuilder.CreateIndex(
                name: "IX_aufAuftragPos_LeistungId",
                table: "aufAuftragPos",
                column: "LeistungId");

            migrationBuilder.CreateIndex(
                name: "IX_aufKunde_Kuerzel",
                table: "aufKunde",
                column: "Kuerzel",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_aufKunde_ParentId_Name",
                table: "aufKunde",
                columns: new[] { "ParentId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aufAuftragPos");

            migrationBuilder.DropTable(
                name: "aufAuftrag");

            migrationBuilder.DropTable(
                name: "aufKunde");
        }
    }
}
