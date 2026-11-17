using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T37_AddTagPerfilVersao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PerfisVersoesIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PerfilIaId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Media = table.Column<double>(type: "REAL", nullable: false),
                    DesvioPadrao = table.Column<double>(type: "REAL", nullable: false),
                    Minimo = table.Column<double>(type: "REAL", nullable: false),
                    Maximo = table.Column<double>(type: "REAL", nullable: false),
                    Amplitude = table.Column<double>(type: "REAL", nullable: false),
                    PercentualZeros = table.Column<double>(type: "REAL", nullable: false),
                    VariacaoMedia = table.Column<double>(type: "REAL", nullable: false),
                    QuantidadePicos = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalRegistrosHistorico = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalRegistrosUsados = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalOutliersRemovidos = table.Column<int>(type: "INTEGER", nullable: false),
                    VariacaoMinimaRelevante = table.Column<double>(type: "REAL", nullable: false),
                    DeadbandSugerido = table.Column<double>(type: "REAL", nullable: false),
                    ConfiancaDeadband = table.Column<double>(type: "REAL", nullable: false),
                    VariacaoMinimaCalculadaAutomaticamente = table.Column<bool>(type: "INTEGER", nullable: false),
                    JustificativaDeadbandSugerido = table.Column<string>(type: "TEXT", nullable: true),
                    DataTreinamento = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Origem = table.Column<string>(type: "TEXT", nullable: false),
                    PeriodoInicio = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PeriodoFim = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SimulacaoId = table.Column<string>(type: "TEXT", nullable: true),
                    DataVersao = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerfisVersoesIa", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PerfisVersoesIa_ClienteId_TagName_DataVersao",
                table: "PerfisVersoesIa",
                columns: new[] { "ClienteId", "TagName", "DataVersao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PerfisVersoesIa");
        }
    }
}
