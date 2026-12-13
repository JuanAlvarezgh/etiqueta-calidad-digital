using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class PuestoOrigenDefecto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "puesto_origen",
                table: "defectos",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "puesto_origen",
                table: "defectos");
        }
    }
}
