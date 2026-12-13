using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Etiqueta.Api.Comun;

// Aplica una acción de la línea de forma segura:
// 1. si el eventoId ya existe, la acción ya se aplicó y no se repite (doble toque, reintento sin red);
// 2. la regla del dominio y el evento se guardan en la misma transacción;
// 3. después de guardar se avisa en tiempo real.
public sealed class Ejecutor(ContextoEtiqueta db, TimeProvider reloj, INotificador notificador)
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    // Los datos del evento llevan los nombres ("Soldadura", "Ok"), no números: el registro se lee sin el código.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public const string CabeceraDuplicado = "X-Duplicado";
    public const string CabeceraDiferido = "X-Diferido";
    public static readonly TimeSpan VentanaDiferido = TimeSpan.FromHours(12);

    public DateTimeOffset Ahora() => reloj.GetUtcNow();

    public DateOnly HoyEnPlanta() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Ahora(), Bogota).DateTime);

    public Task<bool> YaAplicadoAsync(Guid eventoId) => db.Eventos.AnyAsync(e => e.Id == eventoId);

    public static bool EsDiferido(HttpContext http) => http.Request.Headers[CabeceraDiferido] == "1";

    // Hora del hecho. En línea manda el reloj del servidor. Lo que llega tarde desde la cola del dispositivo
    // conserva la hora en que pasó, si es creíble: dentro de las últimas 12 horas y no en el futuro.
    // Si no lo es, se usa la del servidor y el desfase queda en el evento.
    public DateTimeOffset HoraDelHecho(HttpContext http, DateTimeOffset? horaDispositivo)
    {
        var ahora = Ahora();
        if (EsDiferido(http) && horaDispositivo is { } d && d <= ahora.AddMinutes(1) && d >= ahora - VentanaDiferido) return d;
        return ahora;
    }

    // Guarda los cambios pendientes junto con el evento. Devuelve false si otro envío del mismo
    // eventoId ganó la carrera: en ese caso no se guardó nada de esta petición.
    public async Task<bool> GuardarAsync(Guid eventoId, string tipo, string? cabina, BaseLinea? base_, object? datos,
        DateTimeOffset? horaDispositivo, HttpContext http)
    {
        var yo = http.User;
        if (eventoId == Guid.Empty) throw new BadHttpRequestException("Falta el eventoId.");
        var ahora = Ahora();
        db.Eventos.Add(new Evento
        {
            Id = eventoId,
            Tipo = tipo,
            Cabina = cabina,
            UsuarioId = Guid.Parse(yo.FindFirstValue(ClaimTypes.NameIdentifier)!),
            NombreUsuario = yo.FindFirstValue(Reclamos.Nombre) ?? "",
            Rol = yo.FindFirstValue(ClaimTypes.Role) ?? "",
            Turno = Turnos.En(ahora)?.Id,
            Dispositivo = yo.FindFirstValue(Reclamos.Dispositivo),
            Aparato = yo.FindFirstValue(Reclamos.Aparato) is { Length: > 0 } aparato ? aparato : null,
            HoraServidor = ahora,
            HoraDispositivo = horaDispositivo,
            Diferido = EsDiferido(http),
            DesfaseSegundos = horaDispositivo is { } d ? (int)Math.Round((ahora - d).TotalSeconds) : null,
            Datos = JsonSerializer.Serialize(datos ?? new { }, Json),
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            if (await db.Eventos.AsNoTracking().AnyAsync(e => e.Id == eventoId)) return false;
            throw;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            if (await db.Eventos.AsNoTracking().AnyAsync(e => e.Id == eventoId)) return false;
            throw;
        }

        await notificador.PublicarAsync(new Cambio(tipo, cabina, base_?.ToString()));
        return true;
    }

    // Patrón de toda acción sobre un carro: cargarlo completo, aplicar la regla, guardar y devolver su estado.
    public async Task<IResult> SobreCarroAsync(HttpContext http, string cabina, Guid eventoId, string tipo, object? datos,
        DateTimeOffset? horaDispositivo, Func<Carro, Usuario, DateTimeOffset, Task> accion)
    {
        var carro = await db.CarroCompletoAsync(cabina);
        if (carro is null) return Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina });
        if (await YaAplicadoAsync(eventoId)) return Duplicado(http, carro);

        await accion(carro, http.User.Usuario(), HoraDelHecho(http, horaDispositivo));

        if (!await GuardarAsync(eventoId, tipo, cabina, carro.BaseActual, datos, horaDispositivo, http))
            return Duplicado(http, (await db.CarroCompletoAsync(cabina))!);
        return Results.Ok(Dtos.Carro(carro, HoyEnPlanta()));
    }

    private IResult Duplicado(HttpContext http, Carro carro)
    {
        http.Response.Headers[CabeceraDuplicado] = "1";
        return Results.Ok(Dtos.Carro(carro, HoyEnPlanta()));
    }
}
