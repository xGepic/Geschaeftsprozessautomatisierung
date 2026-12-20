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
                    Konfiguration = table.Column<string>(type: "nvarchar(max)", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "Vorgaenge",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Dateiname = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Inhaltstyp = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LaufId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EingegangenAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Zustand = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Extraktion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Korrektur = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    KorrigiertAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Pipeline = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Buchungsnummer = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Pruefgruende = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Betrugsverdacht = table.Column<bool>(type: "bit", nullable: false),
                    ZustandVorFehler = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vorgaenge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Vorgaenge_Laeufe_LaufId",
                        column: x => x.LaufId,
                        principalTable: "Laeufe",
                        principalColumn: "Id");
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
                name: "IX_Laufdokumente_LaufId",
                table: "Laufdokumente",
                column: "LaufId");

            migrationBuilder.CreateIndex(
                name: "IX_Vorgaenge_LaufId_Hash",
                table: "Vorgaenge",
                columns: ["LaufId", "Hash"],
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
                name: "Laufdokumente");

            migrationBuilder.DropTable(
                name: "Vorgangsereignis");

            migrationBuilder.DropTable(
                name: "Vorgaenge");

            migrationBuilder.DropTable(
                name: "Laeufe");
        }
    }
}
