using Etiqueta.Api.Comun;
using Etiqueta.Dominio;

namespace Etiqueta.Api.Tablero;

public static class EndpointsTablero
{
    // ?turno=anterior muestra el turno que terminó antes del actual, completo.
    public static void MapearTablero(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/tablero").WithTags("tablero");

        g.MapGet("/conteos", (string? turno, ServicioTablero s) => s.ConteosAsync(turno == "anterior"))
            .WithName("TableroConteos").Para(Rol.Supervisor, Rol.Administrador);

        g.MapGet("/trazabilidad", (string? turno, ServicioTablero s) => s.TrazabilidadAsync(turno == "anterior"))
            .WithName("TableroTrazabilidad").Para(Rol.Supervisor, Rol.Administrador);

        g.MapGet("/prediccion", (string? turno, string? comparar, ServicioTablero s) => s.PrediccionAsync(turno == "anterior", comparar ?? "ayer"))
            .WithName("TableroPrediccion").Para(Rol.Supervisor, Rol.Administrador);

        // Predicción por lote: qué suele fallar en los carros como los de cada lote del día.
        g.MapGet("/lotes", (DateOnly? fecha, ServicioLotes s) => s.LotesAsync(fecha))
            .WithName("TableroLotes").Para(Rol.Supervisor, Rol.Administrador);

        // Resumen de un turno (por defecto, el que corre o el último), para leer en la reunión de cambio de turno.
        g.MapGet("/resumen", (DateOnly? fecha, string? turno, ServicioLotes s) => s.ResumenAsync(fecha, turno))
            .WithName("TableroResumen").Para(Rol.Supervisor, Rol.Administrador);

        // Lo mismo para un carro: la línea de «carros como este suelen tener…» del inspector y el operario.
        rutas.MapGet("/carros/{cabina}/perfil", async (string cabina, ServicioLotes s) =>
                await s.PerfilDeCarroAsync(cabina) is { } perfil
                    ? Results.Ok(perfil)
                    : Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina }))
            .WithTags("carros").WithName("PerfilCarro").Produces<PerfilDto>().Para([.. Roles.Linea]);
    }
}
