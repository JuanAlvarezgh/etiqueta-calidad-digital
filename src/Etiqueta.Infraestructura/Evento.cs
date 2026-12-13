namespace Etiqueta.Infraestructura;

// Registro inmutable de cada acción en la línea. La clave es el eventoId que genera el dispositivo:
// si la misma acción llega dos veces (red intermitente, doble toque), la segunda se reconoce y no se aplica.
// Nunca se actualiza ni se borra. Más adelante lleva la cadena de hashes para la garantía.
public sealed class Evento
{
    public Guid Id { get; init; }
    public string Tipo { get; init; } = "";
    public string? Cabina { get; init; }
    public Guid UsuarioId { get; init; }
    public string NombreUsuario { get; init; } = "";
    public string Rol { get; init; } = "";
    public string? Turno { get; init; }
    public string? Dispositivo { get; init; }
    public string? Aparato { get; init; }
    public DateTimeOffset HoraServidor { get; init; }
    public DateTimeOffset? HoraDispositivo { get; init; }
    // Llegó tarde, desde la cola del dispositivo (sin red en el momento del hecho).
    public bool Diferido { get; init; }
    // Diferencia entre el reloj del servidor y el del dispositivo. En línea, más de 5 s indica un reloj mal puesto.
    public int? DesfaseSegundos { get; init; }
    public string Datos { get; init; } = "{}";
}
