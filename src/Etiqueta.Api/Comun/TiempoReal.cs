using System.Security.Claims;
using Etiqueta.Api.Sesion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Etiqueta.Api.Comun;

// Aviso de que algo cambió. Lleva lo justo para que cada pantalla decida si vuelve a pedir sus datos:
// el tablero, la lista del inspector o el carro abierto. Nunca lleva los datos completos.
public sealed record Cambio(string Tipo, string? Cabina, string? Base);

// Cada conexión entra al grupo de su sesión: si administración la cierra, el aviso le llega solo a ese celular.
[Authorize]
public sealed class HubPlanta : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirstValue(Reclamos.Sesion), out var sesion))
            await Groups.AddToGroupAsync(Context.ConnectionId, RegistroSesiones.Grupo(sesion));
        await base.OnConnectedAsync();
    }
}

public interface INotificador
{
    Task PublicarAsync(Cambio cambio);
}

// Con menos de 100 conexiones y menos de un evento por segundo, avisar a todos es más simple y robusto
// que mantener grupos. Si la planta crece, se cambia aquí por grupos de base y de rol.
public sealed class NotificadorSignalR(IHubContext<HubPlanta> hub, ILogger<NotificadorSignalR> log) : INotificador
{
    public async Task PublicarAsync(Cambio cambio)
    {
        try
        {
            await hub.Clients.All.SendAsync("cambio", cambio);
        }
        catch (Exception e)
        {
            // El registro ya quedó guardado: un aviso que no sale no puede tumbar la operación.
            log.LogWarning(e, "No se pudo avisar el cambio {Tipo} de {Cabina}", cambio.Tipo, cambio.Cabina);
        }
    }
}
