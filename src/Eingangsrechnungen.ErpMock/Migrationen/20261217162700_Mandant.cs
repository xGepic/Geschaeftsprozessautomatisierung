using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.ErpMock.Migrationen
{
    /// <inheritdoc />
    public partial class Mandant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Buchungen_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen");

            migrationBuilder.AddColumn<string>(
                name: "Mandant",
                table: "Buchungen",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_Mandant_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen",
                columns: new[] { "Mandant", "LieferantSchluessel", "Rechnungsnummer" },
                unique: true,
                filter: "[LieferantSchluessel] IS NOT NULL AND [Rechnungsnummer] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Buchungen_Mandant_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen");

            migrationBuilder.DropColumn(
                name: "Mandant",
                table: "Buchungen");

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_LieferantSchluessel_Rechnungsnummer",
                table: "Buchungen",
                columns: new[] { "LieferantSchluessel", "Rechnungsnummer" },
                unique: true,
                filter: "[LieferantSchluessel] IS NOT NULL AND [Rechnungsnummer] IS NOT NULL");
        }
    }
}
