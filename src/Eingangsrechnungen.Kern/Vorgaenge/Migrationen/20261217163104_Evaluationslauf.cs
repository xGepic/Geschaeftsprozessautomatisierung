using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingangsrechnungen.Kern.Vorgaenge.Migrationen
{
    /// <inheritdoc />
    public partial class Evaluationslauf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vorgaenge_Hash",
                table: "Vorgaenge");

            migrationBuilder.AddColumn<Guid>(
                name: "LaufId",
                table: "Vorgaenge",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Laeufe",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Bezeichnung = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    GestartetAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Quelle = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Teil = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Form = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    KernVersion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Konfiguration = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Kalibrierung = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Laeufe", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Laufdokumente",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LaufId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VorgangId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GroundTruth = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Laufdokumente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Laufdokumente_Laeufe_LaufId",
                        column: x => x.LaufId,
                        principalTable: "Laeufe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_LaufId_Hash",
                table: "Vorgaenge",
                columns: new[] { "LaufId", "Hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Laufdokumente_LaufId",
                table: "Laufdokumente",
                column: "LaufId");

            migrationBuilder.AddForeignKey(
                name: "FK_Vorgaenge_Laeufe_LaufId",
                table: "Vorgaenge",
                column: "LaufId",
                principalTable: "Laeufe",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vorgaenge_Laeufe_LaufId",
                table: "Vorgaenge");

            migrationBuilder.DropTable(
                name: "Laufdokumente");

            migrationBuilder.DropTable(
                name: "Laeufe");

            migrationBuilder.DropIndex(
                name: "IX_Vorgaenge_LaufId_Hash",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "LaufId",
                table: "Vorgaenge");

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_Hash",
                table: "Vorgaenge",
                column: "Hash",
                unique: true);
        }
    }
}
