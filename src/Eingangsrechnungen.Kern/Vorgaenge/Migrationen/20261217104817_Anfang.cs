using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class Anfang : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Vorgaenge",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Dateiname = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Inhaltstyp = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EingegangenAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Zustand = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Extraktion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Buchungsnummer = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vorgaenge", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Vorgangsereignis",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VorgangId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zeitpunkt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Daten = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vorgangsereignis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Vorgangsereignis_Vorgaenge_VorgangId",
                        column: x => x.VorgangId,
                        principalTable: "Vorgaenge",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_Hash",
                table: "Vorgaenge",
                column: "Hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vorgangsereignis_VorgangId",
                table: "Vorgangsereignis",
                column: "VorgangId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Vorgangsereignis");

            migrationBuilder.DropTable(
                name: "Vorgaenge");
        }
    }
}
