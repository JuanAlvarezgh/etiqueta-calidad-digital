using Etiqueta.Api.Carros;
using Etiqueta.Api.Comun;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Garantia;

public sealed record ResultadoBusquedaDto(string Cabina, string Vin, string Modelo, string Color, string OrdenFabricacion, DateTimeOffset? Certificado);

// «integro»: la hoja es la misma que se firmó. «alterado»: algo cambió en la base después de la firma.
// «sin-certificar»: el carro sigue en la línea; todavía no hay hoja firmada.
public sealed record IntegridadDto(string Estado, string? Huella, string Version, DateTimeOffset? CertificadoEn);

public sealed record GarantiaDto(CarroDto Carro, IntegridadDto Integridad);

public static class EndpointsGarantia
{
    public static void MapearGarantia(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/garantia").WithTags("garantia");

        // Hoy se busca hoja por hoja en el archivo. Aquí basta el VIN (completo o sus últimos dígitos), la cabina o la orden.
        g.MapGet("/buscar", async (string? q, ContextoEtiqueta db) =>
            {
                var texto = (q ?? "").Trim().ToUpperInvariant();
                if (texto.Length < 3) return Results.Ok(Array.Empty<ResultadoBusquedaDto>());
                var porVin = texto.Length >= 4;
                var resultados = await db.Carros.AsNoTracking()
                    .Where(c => c.Cabina == texto || c.OrdenFabricacion == texto || c.Vin == texto || (porVin && c.Vin.EndsWith(texto)))
                    .OrderByDescending(c => c.Secuencia).Take(10)
                    .Select(c => new ResultadoBusquedaDto(c.Cabina, c.Vin, c.Modelo, c.Color, c.OrdenFabricacion, c.Certificacion != null ? c.Certificacion.Hora : null))
                    .ToListAsync();
                return Results.Ok(resultados);
            })
            .WithName("BuscarGarantia").Produces<List<ResultadoBusquedaDto>>().Para(Rol.Garantia, Rol.PagadorFinal, Rol.Supervisor);

        g.MapGet("/{cabina}", async (string cabina, ContextoEtiqueta db, Ejecutor ej) =>
                await db.CarroCompletoAsync(cabina) is { } c
                    ? Results.Ok(new GarantiaDto(Dtos.Carro(c, ej.HoyEnPlanta()), Integridad(c)))
                    : Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina }))
            .WithName("Garantia").Produces<GarantiaDto>().ProducesProblem(404).Para(Rol.Garantia, Rol.PagadorFinal, Rol.Supervisor);

        g.MapGet("/{cabina}/verificar", async (string cabina, ContextoEtiqueta db) =>
                await db.CarroCompletoAsync(cabina) is { } c
                    ? Results.Ok(Integridad(c))
                    : Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina }))
            .WithName("VerificarGarantia").Produces<IntegridadDto>().ProducesProblem(404).Para(Rol.Garantia, Rol.PagadorFinal, Rol.Supervisor);
    }

    // La huella se recalcula con lo que hay hoy en la base, no se confía en ningún dato guardado aparte.
    private static IntegridadDto Integridad(Carro c)
    {
        var estado = c.Certificacion is null ? "sin-certificar" : c.HojaIntegra() ? "integro" : "alterado";
        return new IntegridadDto(estado, c.Huella, HuellaDeHoja.Version, c.Certificacion?.Hora);
    }
}
