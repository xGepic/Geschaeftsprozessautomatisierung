using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.ErpMock.Migrationen
{
    /// <inheritdoc />
    public partial class Anfang : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bestellungen",
                columns: table => new
                {
                    Nummer = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    LieferantId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Betrag = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bestellungen", x => x.Nummer);
                });

            migrationBuilder.CreateTable(
                name: "Buchungen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdempotenzKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Lieferant = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Rechnungsnummer = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Bruttobetrag = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Rechnung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GebuchtAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buchungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Lieferanten",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UstIdnr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Iban = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lieferanten", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_IdempotenzKey",
                table: "Buchungen",
                column: "IdempotenzKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Buchungen_Lieferant_Rechnungsnummer",
                table: "Buchungen",
                columns: new[] { "Lieferant", "Rechnungsnummer" },
                unique: true,
                filter: "[Lieferant] IS NOT NULL AND [Rechnungsnummer] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bestellungen");

            migrationBuilder.DropTable(
                name: "Buchungen");

            migrationBuilder.DropTable(
                name: "Lieferanten");
        }
    }
}
