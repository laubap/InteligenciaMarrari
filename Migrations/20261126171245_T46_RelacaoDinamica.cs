using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IAApi.Migrations
{
    /// <inheritdoc />
    public partial class T46_RelacaoDinamica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "MultiplicadorDescontinuidade",
                table: "TagsRelacoesVersoesIa",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SentidoDescontinuidade",
                table: "TagsRelacoesVersoesIa",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TauMinutos",
                table: "TagsRelacoesVersoesIa",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MultiplicadorDescontinuidade",
                table: "TagsRelacoesIa",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SentidoDescontinuidade",
                table: "TagsRelacoesIa",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TauMinutos",
                table: "TagsRelacoesIa",
                type: "REAL",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MultiplicadorDescontinuidade",
                table: "TagsRelacoesVersoesIa");

            migrationBuilder.DropColumn(
                name: "SentidoDescontinuidade",
                table: "TagsRelacoesVersoesIa");

            migrationBuilder.DropColumn(
                name: "TauMinutos",
                table: "TagsRelacoesVersoesIa");

            migrationBuilder.DropColumn(
                name: "MultiplicadorDescontinuidade",
                table: "TagsRelacoesIa");

            migrationBuilder.DropColumn(
                name: "SentidoDescontinuidade",
                table: "TagsRelacoesIa");

            migrationBuilder.DropColumn(
                name: "TauMinutos",
                table: "TagsRelacoesIa");
        }
    }
}
