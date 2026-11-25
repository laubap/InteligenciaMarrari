using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T44_BalancoMassa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TagsBalancosMassaIa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<string>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", nullable: false),
                    Ativo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Fluxos = table.Column<string>(type: "TEXT", nullable: false),
                    Coeficiente = table.Column<double>(type: "REAL", nullable: false),
                    Vies = table.Column<double>(type: "REAL", nullable: false),
                    ToleranciaDeficit = table.Column<double>(type: "REAL", nullable: false),
                    SaltoMaximoPorMinuto = table.Column<double>(type: "REAL", nullable: true),
                    JanelaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    PersistenciaMinutos = table.Column<int>(type: "INTEGER", nullable: true),
                    NivelMinimoAplicavel = table.Column<double>(type: "REAL", nullable: true),
                    NivelMaximoAplicavel = table.Column<double>(type: "REAL", nullable: true),
                    EquipamentoIaId = table.Column<int>(type: "INTEGER", nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", nullable: true),
                    DataCriacao = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DataAtualizacao = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagsBalancosMassaIa", x => x.Id);
                    table.CheckConstraint("CK_TagsBalancosMassaIa_Coeficiente", "\"Coeficiente\" > 0");
                    table.CheckConstraint("CK_TagsBalancosMassaIa_Fluxos", "length(\"Fluxos\") > 0");
                    table.CheckConstraint("CK_TagsBalancosMassaIa_Tolerancia", "\"ToleranciaDeficit\" > 0");
                    table.ForeignKey(
                        name: "FK_TagsBalancosMassaIa_EquipamentosIa_EquipamentoIaId",
                        column: x => x.EquipamentoIaId,
                        principalTable: "EquipamentosIa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TagsBalancosMassaIa_ClienteId_TagName",
                table: "TagsBalancosMassaIa",
                columns: new[] { "ClienteId", "TagName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagsBalancosMassaIa_EquipamentoIaId",
                table: "TagsBalancosMassaIa",
                column: "EquipamentoIaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TagsBalancosMassaIa");
        }
    }
}
