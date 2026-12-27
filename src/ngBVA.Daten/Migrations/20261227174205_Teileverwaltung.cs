using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Teileverwaltung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "teiFamilie",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentId = table.Column<int>(type: "integer", nullable: true),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiFamilie", x => x.Id);
                    table.ForeignKey(
                        name: "FK_teiFamilie_teiFamilie_ParentId",
                        column: x => x.ParentId,
                        principalTable: "teiFamilie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiLagerort",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiLagerort", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "teiLieferant",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Kontaktdaten = table.Column<string>(type: "text", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiLieferant", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "teiMerkmalKatalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiMerkmalKatalog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "teiStueckliste",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Beschreibung = table.Column<string>(type: "text", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiStueckliste", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "teiTeil",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FamilieId = table.Column<int>(type: "integer", nullable: false),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Beschreibung = table.Column<string>(type: "text", nullable: true),
                    MinBestand = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    MaxBestand = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiTeil", x => x.Id);
                    table.ForeignKey(
                        name: "FK_teiTeil_teiFamilie_FamilieId",
                        column: x => x.FamilieId,
                        principalTable: "teiFamilie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiMerkmal",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    Typ = table.Column<int>(type: "integer", nullable: false),
                    Einheit = table.Column<string>(type: "text", nullable: true),
                    KatalogId = table.Column<int>(type: "integer", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiMerkmal", x => x.Id);
                    table.CheckConstraint("CK_teiMerkmal_Typ", "(\"Typ\" = 1 AND \"KatalogId\" IS NULL) OR (\"Typ\" = 2 AND \"KatalogId\" IS NOT NULL AND \"Einheit\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_teiMerkmal_teiMerkmalKatalog_KatalogId",
                        column: x => x.KatalogId,
                        principalTable: "teiMerkmalKatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiMerkmalWert",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KatalogId = table.Column<int>(type: "integer", nullable: false),
                    Wert = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiMerkmalWert", x => x.Id);
                    table.ForeignKey(
                        name: "FK_teiMerkmalWert_teiMerkmalKatalog_KatalogId",
                        column: x => x.KatalogId,
                        principalTable: "teiMerkmalKatalog",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiBuchung",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TeilId = table.Column<int>(type: "integer", nullable: false),
                    LagerortId = table.Column<int>(type: "integer", nullable: false),
                    Buchungsart = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Menge = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Zeitpunkt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Benutzer = table.Column<string>(type: "text", nullable: false),
                    Bemerkung = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiBuchung", x => x.Id);
                    table.CheckConstraint("CK_teiBuchung_Menge", "\"Menge\" > 0");
                    table.ForeignKey(
                        name: "FK_teiBuchung_teiLagerort_LagerortId",
                        column: x => x.LagerortId,
                        principalTable: "teiLagerort",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiBuchung_teiTeil_TeilId",
                        column: x => x.TeilId,
                        principalTable: "teiTeil",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiLieferantTeil",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LieferantId = table.Column<int>(type: "integer", nullable: false),
                    TeilId = table.Column<int>(type: "integer", nullable: false),
                    Artikelnummer = table.Column<string>(type: "text", nullable: true),
                    Einzelpreis = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiLieferantTeil", x => x.Id);
                    table.ForeignKey(
                        name: "FK_teiLieferantTeil_teiLieferant_LieferantId",
                        column: x => x.LieferantId,
                        principalTable: "teiLieferant",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiLieferantTeil_teiTeil_TeilId",
                        column: x => x.TeilId,
                        principalTable: "teiTeil",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiStuecklistePos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StuecklisteId = table.Column<int>(type: "integer", nullable: false),
                    TeilId = table.Column<int>(type: "integer", nullable: false),
                    Menge = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Position = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiStuecklistePos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_teiStuecklistePos_teiStueckliste_StuecklisteId",
                        column: x => x.StuecklisteId,
                        principalTable: "teiStueckliste",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiStuecklistePos_teiTeil_TeilId",
                        column: x => x.TeilId,
                        principalTable: "teiTeil",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiFamilieMerkmal",
                columns: table => new
                {
                    FamilieId = table.Column<int>(type: "integer", nullable: false),
                    MerkmalId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiFamilieMerkmal", x => new { x.FamilieId, x.MerkmalId });
                    table.ForeignKey(
                        name: "FK_teiFamilieMerkmal_teiFamilie_FamilieId",
                        column: x => x.FamilieId,
                        principalTable: "teiFamilie",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiFamilieMerkmal_teiMerkmal_MerkmalId",
                        column: x => x.MerkmalId,
                        principalTable: "teiMerkmal",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teiTeilMerkmal",
                columns: table => new
                {
                    TeilId = table.Column<int>(type: "integer", nullable: false),
                    MerkmalId = table.Column<int>(type: "integer", nullable: false),
                    WertZahl = table.Column<decimal>(type: "numeric", nullable: true),
                    WertText = table.Column<string>(type: "text", nullable: true),
                    MerkmalWertId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teiTeilMerkmal", x => new { x.TeilId, x.MerkmalId });
                    table.CheckConstraint("CK_teiTeilMerkmal_GenauEinWert", "num_nonnulls(\"WertZahl\", \"WertText\", \"MerkmalWertId\") = 1");
                    table.ForeignKey(
                        name: "FK_teiTeilMerkmal_teiMerkmalWert_MerkmalWertId",
                        column: x => x.MerkmalWertId,
                        principalTable: "teiMerkmalWert",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiTeilMerkmal_teiMerkmal_MerkmalId",
                        column: x => x.MerkmalId,
                        principalTable: "teiMerkmal",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teiTeilMerkmal_teiTeil_TeilId",
                        column: x => x.TeilId,
                        principalTable: "teiTeil",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_teiBuchung_LagerortId",
                table: "teiBuchung",
                column: "LagerortId");

            migrationBuilder.CreateIndex(
                name: "IX_teiBuchung_TeilId",
                table: "teiBuchung",
                column: "TeilId");

            migrationBuilder.CreateIndex(
                name: "IX_teiFamilie_ParentId",
                table: "teiFamilie",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_teiFamilieMerkmal_MerkmalId",
                table: "teiFamilieMerkmal",
                column: "MerkmalId");

            migrationBuilder.CreateIndex(
                name: "IX_teiLagerort_Bezeichnung",
                table: "teiLagerort",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiLieferantTeil_LieferantId",
                table: "teiLieferantTeil",
                column: "LieferantId");

            migrationBuilder.CreateIndex(
                name: "IX_teiLieferantTeil_TeilId",
                table: "teiLieferantTeil",
                column: "TeilId");

            migrationBuilder.CreateIndex(
                name: "IX_teiMerkmal_KatalogId",
                table: "teiMerkmal",
                column: "KatalogId");

            migrationBuilder.CreateIndex(
                name: "IX_teiMerkmalWert_KatalogId",
                table: "teiMerkmalWert",
                column: "KatalogId");

            migrationBuilder.CreateIndex(
                name: "IX_teiStueckliste_Bezeichnung",
                table: "teiStueckliste",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiStuecklistePos_StuecklisteId",
                table: "teiStuecklistePos",
                column: "StuecklisteId");

            migrationBuilder.CreateIndex(
                name: "IX_teiStuecklistePos_TeilId",
                table: "teiStuecklistePos",
                column: "TeilId");

            migrationBuilder.CreateIndex(
                name: "IX_teiTeil_Bezeichnung",
                table: "teiTeil",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiTeil_FamilieId",
                table: "teiTeil",
                column: "FamilieId");

            migrationBuilder.CreateIndex(
                name: "IX_teiTeilMerkmal_MerkmalId",
                table: "teiTeilMerkmal",
                column: "MerkmalId");

            migrationBuilder.CreateIndex(
                name: "IX_teiTeilMerkmal_MerkmalWertId",
                table: "teiTeilMerkmal",
                column: "MerkmalWertId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "teiBuchung");

            migrationBuilder.DropTable(
                name: "teiFamilieMerkmal");

            migrationBuilder.DropTable(
                name: "teiLieferantTeil");

            migrationBuilder.DropTable(
                name: "teiStuecklistePos");

            migrationBuilder.DropTable(
                name: "teiTeilMerkmal");

            migrationBuilder.DropTable(
                name: "teiLagerort");

            migrationBuilder.DropTable(
                name: "teiLieferant");

            migrationBuilder.DropTable(
                name: "teiStueckliste");

            migrationBuilder.DropTable(
                name: "teiMerkmalWert");

            migrationBuilder.DropTable(
                name: "teiMerkmal");

            migrationBuilder.DropTable(
                name: "teiTeil");

            migrationBuilder.DropTable(
                name: "teiMerkmalKatalog");

            migrationBuilder.DropTable(
                name: "teiFamilie");
        }
    }
}
