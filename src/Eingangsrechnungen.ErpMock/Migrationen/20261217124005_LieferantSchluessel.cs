using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.ErpMock.Migrationen
{
    /// <inheritdoc />
    public partial class LieferantSchluessel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Buchungen_Lieferant_Rechnungsnummer",
                table: "Buchungen");

            migrationBuilder.AlterColumn<string>(
                name: "Lieferant",
                table: "Buchungen",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LieferantSchluessel",
                table: "Buchungen",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            // Bestehende Buchungen nachtragen (Leerzeichen, Tab, Zeilenumbruch; wie Buchung.Schluessel)
            migrationBuilder.Sql("""
                UPDATE Buchungen SET LieferantSchluessel =
                    LEFT(UPPER(REPLACE(REPLACE(REPLACE(REPLACE(Lieferant, ' ', ''), CHAR(9), ''), CHAR(10), ''), CHAR(13), '')), 200)
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen",
                columns: new[] { "LieferantSchluessel", "Rechnungsnummer" },
                unique: true,
                filter: "[LieferantSchluessel] IS NOT NULL AND [Rechnungsnummer] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Buchungen_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen");

            migrationBuilder.DropColumn(
                name: "LieferantSchluessel",
                table: "Buchungen");

            migrationBuilder.AlterColumn<string>(
                name: "Lieferant",
                table: "Buchungen",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_Lieferant_Rechnungsnummer",
                table: "Buchungen",
                columns: new[] { "Lieferant", "Rechnungsnummer" },
                unique: true,
                filter: "[Lieferant] IS NOT NULL AND [Rechnungsnummer] IS NOT NULL");
        }
    }
}
