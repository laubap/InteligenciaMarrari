using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T47_DetalheTecnico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnomaliasDetalhesTecnicosIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AnomaliaDetectadaId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    DataHoraLeitura = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DetalheJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnomaliasDetalhesTecnicosIa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnomaliasDetalhesTecnicosIa_AnomaliasDetectadas_AnomaliaDetectadaId",
                        column: x => x.AnomaliaDetectadaId,
                        principalTable: "AnomaliasDetectadas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnomaliasDetalhesTecnicosIa_AnomaliaDetectadaId",
                table: "AnomaliasDetalhesTecnicosIa",
                column: "AnomaliaDetectadaId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnomaliasDetalhesTecnicosIa");
        }
    }
}
