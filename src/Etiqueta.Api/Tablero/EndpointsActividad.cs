using System.Text.Json;
using Etiqueta.Api.Comun;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Tablero;

public sealed record ActividadDto(Guid Id, string Tipo, string? Cabina, string Nombre, string Rol, string? Aparato,
    DateTimeOffset Hora, DateTimeOffset? HoraHecho, bool Diferido, JsonElement? Datos);

// Lo que pasó en la planta, acción por acción, tal como quedó en el registro de eventos: quién, desde qué
// aparato y a qué hora llegó. Con esto el recorrido de prueba comprueba que cada aparato está conectado
// y TI puede seguir la actividad en vivo. Los datos de las acciones de administración no se muestran.
public static class EndpointsActividad
{
    private const int Maximo = 200;

    public static void MapearActividad(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/actividad", async (DateTimeOffset? desde, ContextoEtiqueta db, TimeProvider reloj) =>
            {
                var limite = desde ?? reloj.GetUtcNow().AddHours(-1);
                var eventos = await db.Eventos.AsNoTracking()
                    .Where(e => e.HoraServidor > limite)
                    .OrderByDescending(e => e.HoraServidor)
                    .Take(Maximo)
                    .ToListAsync();
                return eventos.Select(e => new ActividadDto(e.Id, e.Tipo, e.Cabina, e.NombreUsuario, e.Rol, e.Aparato,
                    e.HoraServidor, e.Diferido ? e.HoraDispositivo : null, e.Diferido,
                    e.Tipo.StartsWith("admin.") ? null : JsonDocument.Parse(e.Datos).RootElement.Clone()));
            })
            .WithTags("actividad").WithName("Actividad").Para(Rol.Supervisor, Rol.Administrador);
    }
}
