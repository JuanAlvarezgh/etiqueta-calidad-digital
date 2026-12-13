using Etiqueta.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Etiqueta.Infraestructura;

// La base conoce los límites definitivos de las columnas. Esta revisión única evita que un texto de
// cualquier endpoint termine como una excepción de PostgreSQL y conserva códigos iguales para la app.
public static class ValidadorDeTextos
{
    public static void Validar(string? valor, string campo, int? maximo, bool obligatorio)
    {
        if (obligatorio && string.IsNullOrWhiteSpace(valor))
            throw new ReglaDeNegocioException("comun.textoObligatorio", "Escriba el campo obligatorio.", new { campo });
        // Saltos de línea y tabuladores sí valen (la descripción se escribe en un cuadro de varias líneas).
        if (valor?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true)
            throw new ReglaDeNegocioException("comun.textoInvalido", "El texto tiene caracteres no permitidos.", new { campo });
        if (maximo is { } limite && valor is { Length: var largo } && largo > limite)
            throw new ReglaDeNegocioException("comun.textoLargo", "El texto supera el largo permitido.", new { campo, maximo = limite });
    }

    public static void Validar(ChangeTracker cambios)
    {
        foreach (var entrada in cambios.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        foreach (var propiedad in entrada.Properties.Where(p => p.Metadata.ClrType == typeof(string) && p.Metadata.GetMaxLength() is not null))
        {
            if (entrada.State == EntityState.Modified && !propiedad.IsModified) continue;

            var valor = propiedad.CurrentValue as string;
            var campo = propiedad.Metadata.GetColumnName() ?? propiedad.Metadata.Name;
            // Aquí solo largo y caracteres: hay columnas obligatorias que llevan texto vacío a propósito (un puesto sin
            // nombre, por ejemplo). Lo obligatorio lo revisa cada regla con Validar(..., obligatorio: true).
            Validar(valor, campo, propiedad.Metadata.GetMaxLength(), obligatorio: false);
        }
    }
}
