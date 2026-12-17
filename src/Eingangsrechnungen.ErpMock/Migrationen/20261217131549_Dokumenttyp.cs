using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.ErpMock.Migrationen
{
    /// <inheritdoc />
    public partial class Dokumenttyp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dokumenttyp",
                table: "Buchungen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Rechnung");  // Buchungen vor dieser Migration waren alle Rechnungen
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Dokumenttyp",
                table: "Buchungen");
        }
    }
}
