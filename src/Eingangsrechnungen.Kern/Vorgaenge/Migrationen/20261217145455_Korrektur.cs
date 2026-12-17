using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class Korrektur : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Korrektur",
                table: "Vorgaenge",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Korrektur",
                table: "Vorgaenge");
        }
    }
}
