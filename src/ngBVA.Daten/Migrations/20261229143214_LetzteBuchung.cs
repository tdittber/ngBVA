using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class LetzteBuchung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LetzteBuchungAm",
                table: "teiTeil",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LetzterLagerortId",
                table: "teiTeil",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LetzteBuchungAm",
                table: "teiLagerort",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LetztesTeilId",
                table: "teiLagerort",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_teiTeil_LetzterLagerortId",
                table: "teiTeil",
                column: "LetzterLagerortId");

            migrationBuilder.CreateIndex(
                name: "IX_teiLagerort_LetztesTeilId",
                table: "teiLagerort",
                column: "LetztesTeilId");

            migrationBuilder.AddForeignKey(
                name: "FK_teiLagerort_teiTeil_LetztesTeilId",
                table: "teiLagerort",
                column: "LetztesTeilId",
                principalTable: "teiTeil",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_teiTeil_teiLagerort_LetzterLagerortId",
                table: "teiTeil",
                column: "LetzterLagerortId",
                principalTable: "teiLagerort",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Vorhandene Buchungen nachtragen. Bei einer Umbuchung haben beide Buchungen denselben Zeitpunkt, dann gilt der Zugang.
            migrationBuilder.Sql("""
                UPDATE "teiTeil" t SET "LetzteBuchungAm" = b."Zeitpunkt", "LetzterLagerortId" = b."LagerortId"
                FROM (SELECT DISTINCT ON ("TeilId") "TeilId", "LagerortId", "Zeitpunkt" FROM "teiBuchung"
                      ORDER BY "TeilId", "Zeitpunkt" DESC, "Buchungsart" = 'Zugang' DESC, "Id" DESC) b
                WHERE b."TeilId" = t."Id";

                UPDATE "teiLagerort" l SET "LetzteBuchungAm" = b."Zeitpunkt", "LetztesTeilId" = b."TeilId"
                FROM (SELECT DISTINCT ON ("LagerortId") "LagerortId", "TeilId", "Zeitpunkt" FROM "teiBuchung"
                      ORDER BY "LagerortId", "Zeitpunkt" DESC, "Id" DESC) b
                WHERE b."LagerortId" = l."Id";
                """);

            // Eine spätere Buchung bleibt stehen, auch wenn eine frühere erst danach gespeichert wird.
            migrationBuilder.Sql("""
                CREATE FUNCTION "teiBuchung_LetzteBuchung"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE "teiTeil" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetzterLagerortId" = NEW."LagerortId"
                    WHERE "Id" = NEW."TeilId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    UPDATE "teiLagerort" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetztesTeilId" = NEW."TeilId"
                    WHERE "Id" = NEW."LagerortId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    RETURN NULL;
                END;
                $$;

                CREATE TRIGGER "teiBuchung_LetzteBuchung" AFTER INSERT ON "teiBuchung"
                FOR EACH ROW EXECUTE FUNCTION "teiBuchung_LetzteBuchung"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "teiBuchung_LetzteBuchung" ON "teiBuchung";
                DROP FUNCTION "teiBuchung_LetzteBuchung"();
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_teiLagerort_teiTeil_LetztesTeilId",
                table: "teiLagerort");

            migrationBuilder.DropForeignKey(
                name: "FK_teiTeil_teiLagerort_LetzterLagerortId",
                table: "teiTeil");

            migrationBuilder.DropIndex(
                name: "IX_teiTeil_LetzterLagerortId",
                table: "teiTeil");

            migrationBuilder.DropIndex(
                name: "IX_teiLagerort_LetztesTeilId",
                table: "teiLagerort");

            migrationBuilder.DropColumn(
                name: "LetzteBuchungAm",
                table: "teiTeil");

            migrationBuilder.DropColumn(
                name: "LetzterLagerortId",
                table: "teiTeil");

            migrationBuilder.DropColumn(
                name: "LetzteBuchungAm",
                table: "teiLagerort");

            migrationBuilder.DropColumn(
                name: "LetztesTeilId",
                table: "teiLagerort");
        }
    }
}
