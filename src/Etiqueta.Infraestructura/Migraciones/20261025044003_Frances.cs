using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class Frances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "fr",
                table: "catalogos",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fr",
                table: "catalogos");
        }
    }
}
