using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class Korrekturauswahl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KorrekturLieferant",
                table: "Vorgaenge",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "KorrigiertAm",
                table: "Vorgaenge",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_LaufId_KorrekturLieferant_KorrigiertAm",
                table: "Vorgaenge",
                columns: new[] { "LaufId", "KorrekturLieferant", "KorrigiertAm" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vorgaenge_LaufId_KorrekturLieferant_KorrigiertAm",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "KorrekturLieferant",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "KorrigiertAm",
                table: "Vorgaenge");
        }
    }
}
