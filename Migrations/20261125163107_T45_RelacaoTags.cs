using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T45_RelacaoTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TagsRelacoesIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Nome = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Entradas = table.Column<string>(type: "TEXT", nullable: false),
                    Intercepto = table.Column<double>(type: "REAL", nullable: false),
                    Sigma1Minuto = table.Column<double>(type: "REAL", nullable: false),
                    ToleranciaDesvio = table.Column<double>(type: "REAL", nullable: false),
                    Multiplicador = table.Column<double>(type: "REAL", nullable: false),
                    CondicaoEstado = table.Column<string>(type: "TEXT", nullable: true),
                    JanelaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    PersistenciaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    PeriodoInicio = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PeriodoFim = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Pontos = table.Column<int>(type: "INTEGER", nullable: true),
                    R2 = table.Column<double>(type: "REAL", nullable: true),
                    SimulacaoId = table.Column<string>(type: "TEXT", nullable: true),
                    EquipamentoIaId = table.Column<int>(type: "INTEGER", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsRelacoesIa", x => x.Id);
                    table.CheckConstraint("CK_TagsRelacoesIa_Entradas", "length(\"Entradas\") > 0");
                    table.CheckConstraint("CK_TagsRelacoesIa_Multiplicador", "\"Multiplicador\" > 0");
                    table.CheckConstraint("CK_TagsRelacoesIa_Nome", "length(\"Nome\") > 0");
                    table.CheckConstraint("CK_TagsRelacoesIa_Sigma", "\"Sigma1Minuto\" > 0");
                    table.CheckConstraint("CK_TagsRelacoesIa_Tolerancia", "\"ToleranciaDesvio\" > 0");
                    table.ForeignKey(
                        name: "FK_TagsRelacoesIa_EquipamentosIa_EquipamentoIaId",
                        column: x => x.EquipamentoIaId,
                        principalTable: "EquipamentosIa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TagsRelacoesVersoesIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RelacaoIaId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Nome = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Entradas = table.Column<string>(type: "TEXT", nullable: false),
                    Intercepto = table.Column<double>(type: "REAL", nullable: false),
                    Sigma1Minuto = table.Column<double>(type: "REAL", nullable: false),
                    ToleranciaDesvio = table.Column<double>(type: "REAL", nullable: false),
                    Multiplicador = table.Column<double>(type: "REAL", nullable: false),
                    CondicaoEstado = table.Column<string>(type: "TEXT", nullable: true),
                    JanelaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    PersistenciaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    PeriodoInicio = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PeriodoFim = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Pontos = table.Column<int>(type: "INTEGER", nullable: true),
                    R2 = table.Column<double>(type: "REAL", nullable: true),
                    SimulacaoId = table.Column<string>(type: "TEXT", nullable: true),
                    EquipamentoIaId = table.Column<int>(type: "INTEGER", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Origem = table.Column<string>(type: "TEXT", nullable: false),
                    DataVersao = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsRelacoesVersoesIa", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TagsRelacoesIa_ClienteId_TagName_Nome",
                table: "TagsRelacoesIa",
                columns: new[] { "ClienteId", "TagName", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagsRelacoesIa_EquipamentoIaId",
                table: "TagsRelacoesIa",
                column: "EquipamentoIaId");

            migrationBuilder.CreateIndex(
                name: "IX_TagsRelacoesVersoesIa_ClienteId_RelacaoIaId",
                table: "TagsRelacoesVersoesIa",
                columns: new[] { "ClienteId", "RelacaoIaId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TagsRelacoesIa");

            migrationBuilder.DropTable(
                name: "TagsRelacoesVersoesIa");
        }
    }
}
