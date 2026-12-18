using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class AdrBildabgleich : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ohne Eskalation gilt nur noch eine Antwort: Bei eskalierten Vorgängen bleibt die geltende, die des großen Modells.
            migrationBuilder.Sql("UPDATE Vorgaenge SET Extraktion = Eskalation WHERE Eskalation IS NOT NULL");

            migrationBuilder.DropIndex(
                name: "IX_Vorgaenge_LaufId_KorrekturLieferant_KorrigiertAm",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "Eskalation",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "KorrekturLieferant",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "Kalibrierung",
                table: "Laeufe");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Eskalation",
                table: "Vorgaenge",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KorrekturLieferant",
                table: "Vorgaenge",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kalibrierung",
                table: "Laeufe",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_LaufId_KorrekturLieferant_KorrigiertAm",
                table: "Vorgaenge",
                columns: new[] { "LaufId", "KorrekturLieferant", "KorrigiertAm" });
        }
    }
}
