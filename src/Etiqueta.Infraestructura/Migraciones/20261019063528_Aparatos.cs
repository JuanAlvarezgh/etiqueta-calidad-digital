using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class Aparatos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "aparato",
                table: "sesiones",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "aparato",
                table: "eventos",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "aparato",
                table: "sesiones");

            migrationBuilder.DropColumn(
                name: "aparato",
                table: "eventos");
        }
    }
}
