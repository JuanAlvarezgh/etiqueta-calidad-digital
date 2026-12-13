using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Etiqueta.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class LotesGanchosYDescripcion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "descripcion",
                table: "defectos",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "cantidad_lote",
                table: "carros",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "destino",
                table: "carros",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fecha_programada",
                table: "carros",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lote",
                table: "carros",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "posicion_lote",
                table: "carros",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prefijo",
                table: "carros",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "turno_programado",
                table: "carros",
                type: "character varying(1)",
                maxLength: 1,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "version_comercial",
                table: "carros",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_carros_fecha_programada_prefijo_lote_posicion_lote",
                table: "carros",
                columns: new[] { "fecha_programada", "prefijo", "lote", "posicion_lote" },
                unique: true,
                filter: "fecha_programada IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_carros_fecha_programada_secuencia",
                table: "carros",
                columns: new[] { "fecha_programada", "secuencia" });

            migrationBuilder.CreateIndex(
                name: "ix_carros_version_comercial_destino",
                table: "carros",
                columns: new[] { "version_comercial", "destino" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_carros_fecha_programada_prefijo_lote_posicion_lote",
                table: "carros");

            migrationBuilder.DropIndex(
                name: "ix_carros_fecha_programada_secuencia",
                table: "carros");

            migrationBuilder.DropIndex(
                name: "ix_carros_version_comercial_destino",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "descripcion",
                table: "defectos");

            migrationBuilder.DropColumn(
                name: "cantidad_lote",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "destino",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "fecha_programada",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "lote",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "posicion_lote",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "prefijo",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "turno_programado",
                table: "carros");

            migrationBuilder.DropColumn(
                name: "version_comercial",
                table: "carros");
        }
    }
}
