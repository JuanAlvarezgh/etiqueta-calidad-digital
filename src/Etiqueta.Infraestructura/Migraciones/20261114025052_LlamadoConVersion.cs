using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <summary>
    /// El llamado usa la columna de sistema xmin de PostgreSQL como versión (dos personas que atienden a la vez:
    /// gana la primera). xmin existe siempre en toda tabla, así que no hay nada que crear: la migración solo deja
    /// el modelo al día.
    /// </summary>
    public partial class LlamadoConVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
