using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class EventosDiferidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "desfase_segundos",
                table: "eventos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "diferido",
                table: "eventos",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "desfase_segundos",
                table: "eventos");

            migrationBuilder.DropColumn(
                name: "diferido",
                table: "eventos");
        }
    }
}
