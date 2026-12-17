using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class Pruefgruende : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Betrugsverdacht",
                table: "Vorgaenge",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Pruefgruende",
                table: "Vorgaenge",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Betrugsverdacht",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "Pruefgruende",
                table: "Vorgaenge");
        }
    }
}
