using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class Administracion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "debe_cambiar_clave",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "catalogos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lista = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    texto = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    pt = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    en = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    ko = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_catalogos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sesiones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dispositivo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vence = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cierre = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cerrada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre_cerro = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sesiones", x => x.id);
                    table.ForeignKey(
                        name: "fk_sesiones_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_catalogos_lista_texto",
                table: "catalogos",
                columns: new[] { "lista", "texto" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesiones_usuario_id",
                table: "sesiones",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_sesiones_vence",
                table: "sesiones",
                column: "vence",
                filter: "cerrada_en IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "catalogos");

            migrationBuilder.DropTable(
                name: "sesiones");

            migrationBuilder.DropColumn(
                name: "debe_cambiar_clave",
                table: "usuarios");
        }
    }
}
