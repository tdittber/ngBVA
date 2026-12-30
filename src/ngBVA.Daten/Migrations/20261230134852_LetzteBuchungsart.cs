using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ngBVA.Daten.Migrations
{
    /// <inheritdoc />
    public partial class LetzteBuchungsart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LetzteBuchungsart",
                table: "teiTeil",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Zur bereits gemerkten letzten Buchung die Art nachtragen.
            migrationBuilder.Sql("""
                UPDATE "teiTeil" t SET "LetzteBuchungsart" =
                    (SELECT b."Buchungsart" FROM "teiBuchung" b
                     WHERE b."TeilId" = t."Id" AND b."LagerortId" = t."LetzterLagerortId" AND b."Zeitpunkt" = t."LetzteBuchungAm"
                     ORDER BY b."Id" DESC LIMIT 1);
                """);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION "teiBuchung_LetzteBuchung"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE "teiTeil" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetzterLagerortId" = NEW."LagerortId", "LetzteBuchungsart" = NEW."Buchungsart"
                    WHERE "Id" = NEW."TeilId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    UPDATE "teiLagerort" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetztesTeilId" = NEW."TeilId"
                    WHERE "Id" = NEW."LagerortId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    RETURN NULL;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION "teiBuchung_LetzteBuchung"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE "teiTeil" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetzterLagerortId" = NEW."LagerortId"
                    WHERE "Id" = NEW."TeilId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    UPDATE "teiLagerort" SET "LetzteBuchungAm" = NEW."Zeitpunkt", "LetztesTeilId" = NEW."TeilId"
                    WHERE "Id" = NEW."LagerortId" AND ("LetzteBuchungAm" IS NULL OR "LetzteBuchungAm" <= NEW."Zeitpunkt");
                    RETURN NULL;
                END;
                $$;
                """);

            migrationBuilder.DropColumn(
                name: "LetzteBuchungsart",
                table: "teiTeil");
        }
    }
}
