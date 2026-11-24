using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T43_AddRegrasTag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TagsContadoresVidaIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    AvancoEsperadoPorMinuto = table.Column<double>(type: "REAL", nullable: false),
                    ValorMaximo = table.Column<double>(type: "REAL", nullable: true),
                    ToleranciaPercentual = table.Column<double>(type: "REAL", nullable: true),
                    JanelaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsContadoresVidaIa", x => x.Id);
                    table.CheckConstraint("CK_TagsContadoresVidaIa_Avanco", "\"AvancoEsperadoPorMinuto\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "TagsEstadosEquipamentoIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    EquipamentoIaId = table.Column<int>(type: "INTEGER", nullable: false),
                    EstadosAnomalos = table.Column<string>(type: "TEXT", nullable: false),
                    ToleranciaEstado = table.Column<double>(type: "REAL", nullable: false),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsEstadosEquipamentoIa", x => x.Id);
                    table.CheckConstraint("CK_TagsEstadosEquipamentoIa_Estados", "length(\"EstadosAnomalos\") > 0");
                    table.ForeignKey(
                        name: "FK_TagsEstadosEquipamentoIa_EquipamentosIa_EquipamentoIaId",
                        column: x => x.EquipamentoIaId,
                        principalTable: "EquipamentosIa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TagsFaixasValidasIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Minimo = table.Column<double>(type: "REAL", nullable: false),
                    Maximo = table.Column<double>(type: "REAL", nullable: false),
                    MinimoIndicaFalha = table.Column<bool>(type: "INTEGER", nullable: false),
                    MaximoIndicaFalha = table.Column<bool>(type: "INTEGER", nullable: false),
                    Tolerancia = table.Column<double>(type: "REAL", nullable: false),
                    RetencaoMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsFaixasValidasIa", x => x.Id);
                    table.CheckConstraint("CK_TagsFaixasValidasIa_Faixa", "\"Maximo\" > \"Minimo\"");
                });

            migrationBuilder.CreateTable(
                name: "TagsValoresCongeladosIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    MinimoPontos = table.Column<int>(type: "INTEGER", nullable: true),
                    MinimoMinutos = table.Column<double>(type: "REAL", nullable: true),
                    ToleranciaIgualdade = table.Column<double>(type: "REAL", nullable: true),
                    MinutosRepouso = table.Column<double>(type: "REAL", nullable: true),
                    JanelaAnteriorPontos = table.Column<int>(type: "INTEGER", nullable: true),
                    TaxaMaximaPassosIguaisAntes = table.Column<double>(type: "REAL", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsValoresCongeladosIa", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TagsContadoresVidaIa_ClienteId_TagName",
                table: "TagsContadoresVidaIa",
                columns: new[] { "ClienteId", "TagName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagsEstadosEquipamentoIa_ClienteId_TagName",
                table: "TagsEstadosEquipamentoIa",
                columns: new[] { "ClienteId", "TagName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagsEstadosEquipamentoIa_EquipamentoIaId",
                table: "TagsEstadosEquipamentoIa",
                column: "EquipamentoIaId");

            migrationBuilder.CreateIndex(
                name: "IX_TagsFaixasValidasIa_ClienteId_TagName",
                table: "TagsFaixasValidasIa",
                columns: new[] { "ClienteId", "TagName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagsValoresCongeladosIa_ClienteId_TagName",
                table: "TagsValoresCongeladosIa",
                columns: new[] { "ClienteId", "TagName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TagsContadoresVidaIa");

            migrationBuilder.DropTable(
                name: "TagsEstadosEquipamentoIa");

            migrationBuilder.DropTable(
                name: "TagsFaixasValidasIa");

            migrationBuilder.DropTable(
                name: "TagsValoresCongeladosIa");
        }
    }
}
