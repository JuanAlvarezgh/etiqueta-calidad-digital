using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class Dominio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "carros",
                columns: table => new
                {
                    cabina = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    vin = table.Column<string>(type: "character varying(17)", maxLength: 17, nullable: false),
                    modelo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    color = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    secuencia = table.Column<int>(type: "integer", nullable: false),
                    orden_fabricacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha_alta = table.Column<DateOnly>(type: "date", nullable: false),
                    motor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    tarjeta_actual = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                    ubicacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    chasis_confirmado = table.Column<bool>(type: "boolean", nullable: false),
                    certificado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    certificado_nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    certificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carros", x => x.cabina);
                });

            migrationBuilder.CreateTable(
                name: "eventos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_usuario = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    rol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    turno = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    dispositivo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    hora_servidor = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hora_dispositivo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    datos = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "llamados",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    @base = table.Column<string>(name: "base", type: "character varying(20)", maxLength: 20, nullable: false),
                    puesto = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    texto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    estado = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    creado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_creador = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atendido_por = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre_atendio = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    hora_atencion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llamados", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tarjetas",
                columns: table => new
                {
                    numero = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    uid_nfc = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    estado = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cabina_actual = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    ultima_lectura = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tarjetas", x => x.numero);
                });

            migrationBuilder.CreateTable(
                name: "defectos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    @base = table.Column<string>(name: "base", type: "character varying(20)", maxLength: 20, nullable: false),
                    pieza = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    celda = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    sistema = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    problema = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sello_recuperacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    recuperado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    hora_recuperacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sello_validacion = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    validado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_defectos", x => x.id);
                    table.ForeignKey(
                        name: "fk_defectos_carros_cabina",
                        column: x => x.cabina,
                        principalTable: "carros",
                        principalColumn: "cabina",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "escaneos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_escaneos", x => x.id);
                    table.ForeignKey(
                        name: "fk_escaneos_carros_cabina",
                        column: x => x.cabina,
                        principalTable: "carros",
                        principalColumn: "cabina",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ficha_madc",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    sistema = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    piezas_intervenidas = table.Column<string[]>(type: "text[]", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sello = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ficha_madc", x => x.id);
                    table.ForeignKey(
                        name: "fk_ficha_madc_carros_cabina",
                        column: x => x.cabina,
                        principalTable: "carros",
                        principalColumn: "cabina",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vobos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    recuadro = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    resultado = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    detalle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    datos = table.Column<string>(type: "text", nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_usuario = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cabina = table.Column<string>(type: "character varying(12)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vobos", x => x.id);
                    table.ForeignKey(
                        name: "fk_vobos_carros_cabina",
                        column: x => x.cabina,
                        principalTable: "carros",
                        principalColumn: "cabina",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "asignaciones_tarjeta",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cabina = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tarjeta = table.Column<string>(type: "character varying(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asignaciones_tarjeta", x => x.id);
                    table.ForeignKey(
                        name: "fk_asignaciones_tarjeta_tarjetas_tarjeta",
                        column: x => x.tarjeta,
                        principalTable: "tarjetas",
                        principalColumn: "numero",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "movimientos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    accion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_usuario = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    sello = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detalle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    defecto_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_movimientos", x => x.id);
                    table.ForeignKey(
                        name: "fk_movimientos_defectos_defecto_id",
                        column: x => x.defecto_id,
                        principalTable: "defectos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_asignaciones_tarjeta_cabina",
                table: "asignaciones_tarjeta",
                column: "cabina");

            migrationBuilder.CreateIndex(
                name: "ix_asignaciones_tarjeta_tarjeta",
                table: "asignaciones_tarjeta",
                column: "tarjeta");

            migrationBuilder.CreateIndex(
                name: "ix_carros_orden_fabricacion",
                table: "carros",
                column: "orden_fabricacion");

            migrationBuilder.CreateIndex(
                name: "ix_carros_secuencia",
                table: "carros",
                column: "secuencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_carros_tarjeta_actual",
                table: "carros",
                column: "tarjeta_actual",
                unique: true,
                filter: "tarjeta_actual IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_carros_ubicacion",
                table: "carros",
                column: "ubicacion");

            migrationBuilder.CreateIndex(
                name: "ix_carros_vin",
                table: "carros",
                column: "vin",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_defectos_base_estado",
                table: "defectos",
                columns: new[] { "base", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_defectos_cabina",
                table: "defectos",
                column: "cabina");

            migrationBuilder.CreateIndex(
                name: "ix_defectos_creado_en",
                table: "defectos",
                column: "creado_en");

            migrationBuilder.CreateIndex(
                name: "ix_escaneos_cabina_hora",
                table: "escaneos",
                columns: new[] { "cabina", "hora" });

            migrationBuilder.CreateIndex(
                name: "ix_eventos_cabina",
                table: "eventos",
                column: "cabina");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_hora_servidor",
                table: "eventos",
                column: "hora_servidor");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_tipo",
                table: "eventos",
                column: "tipo");

            migrationBuilder.CreateIndex(
                name: "ix_ficha_madc_cabina",
                table: "ficha_madc",
                column: "cabina");

            migrationBuilder.CreateIndex(
                name: "ix_llamados_estado_base",
                table: "llamados",
                columns: new[] { "estado", "base" });

            migrationBuilder.CreateIndex(
                name: "ix_llamados_hora",
                table: "llamados",
                column: "hora");

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_defecto_id",
                table: "movimientos",
                column: "defecto_id");

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_hora",
                table: "movimientos",
                column: "hora");

            migrationBuilder.CreateIndex(
                name: "ix_tarjetas_cabina_actual",
                table: "tarjetas",
                column: "cabina_actual",
                unique: true,
                filter: "cabina_actual IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tarjetas_estado",
                table: "tarjetas",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "ix_tarjetas_uid_nfc",
                table: "tarjetas",
                column: "uid_nfc",
                unique: true,
                filter: "uid_nfc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vobos_cabina_recuadro",
                table: "vobos",
                columns: new[] { "cabina", "recuadro" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asignaciones_tarjeta");

            migrationBuilder.DropTable(
                name: "escaneos");

            migrationBuilder.DropTable(
                name: "eventos");

            migrationBuilder.DropTable(
                name: "ficha_madc");

            migrationBuilder.DropTable(
                name: "llamados");

            migrationBuilder.DropTable(
                name: "movimientos");

            migrationBuilder.DropTable(
                name: "vobos");

            migrationBuilder.DropTable(
                name: "tarjetas");

            migrationBuilder.DropTable(
                name: "defectos");

            migrationBuilder.DropTable(
                name: "carros");
        }
    }
}
