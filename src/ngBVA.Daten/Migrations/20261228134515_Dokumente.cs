using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class Dokumente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "dokArt",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    IstBild = table.Column<bool>(type: "boolean", nullable: false),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dokArt", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dokDokument",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArtId = table.Column<int>(type: "integer", nullable: false),
                    Bezeichnung = table.Column<string>(type: "text", nullable: false),
                    DokPfad = table.Column<string>(type: "text", nullable: false),
                    Zeitstempel = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Benutzer = table.Column<string>(type: "text", nullable: true),
                    AktivKz = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dokDokument", x => x.Id);
                    table.ForeignKey(
                        name: "FK_dokDokument_dokArt_ArtId",
                        column: x => x.ArtId,
                        principalTable: "dokArt",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "dokDok2Tab",
                columns: table => new
                {
                    DokumentId = table.Column<int>(type: "integer", nullable: false),
                    KlasseId = table.Column<int>(type: "integer", nullable: false),
                    KlasseKey = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dokDok2Tab", x => new { x.DokumentId, x.KlasseId, x.KlasseKey });
                    table.ForeignKey(
                        name: "FK_dokDok2Tab_dokDokument_DokumentId",
                        column: x => x.DokumentId,
                        principalTable: "dokDokument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "dokArt",
                columns: new[] { "Id", "AktivKz", "Bezeichnung", "IstBild" },
                values: new object[,]
                {
                    { 1, true, "Datenblatt", false },
                    { 2, true, "Bild", true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_dokArt_Bezeichnung",
                table: "dokArt",
                column: "Bezeichnung",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dokDok2Tab_KlasseId_KlasseKey",
                table: "dokDok2Tab",
                columns: new[] { "KlasseId", "KlasseKey" });

            migrationBuilder.CreateIndex(
                name: "IX_dokDokument_ArtId",
                table: "dokDokument",
                column: "ArtId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dokDok2Tab");

            migrationBuilder.DropTable(
                name: "dokDokument");

            migrationBuilder.DropTable(
                name: "dokArt");
        }
    }
}
