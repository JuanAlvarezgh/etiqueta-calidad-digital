using System.Security.Claims;
using Etiqueta.Dominio;

namespace Etiqueta.Api.Sesion;

// Nombres de los datos que viajan en la cookie de sesión.
public static class Reclamos
{
    public const string Sesion = "sid";
    public const string Nombre = "nombre";
    public const string Iniciales = "iniciales";
    public const string Base = "base";
    public const string Puesto = "puesto";
    public const string Idioma = "idioma";
    public const string Turno = "turno";
    public const string Dispositivo = "dispositivo";
    public const string Aparato = "aparato";
    // Presente mientras la persona no cambie la contraseña temporal que le dio administración.
    public const string CambiarClave = "cambiar_clave";

    // Valor del reclamo «turno» cuando la persona entró fuera de turno.
    public const string FueraDeTurno = "fuera";

    public static string ValorTurno(Turno? turno) => turno?.Id ?? FueraDeTurno;

    public static Usuario Usuario(this ClaimsPrincipal p) => new(
        Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!),
        p.FindFirstValue(Nombre)!,
        p.FindFirstValue(Iniciales)!,
        Enum.Parse<Rol>(p.FindFirstValue(ClaimTypes.Role)!),
        p.FindFirstValue(Base) is { Length: > 0 } b ? Enum.Parse<BaseLinea>(b) : null,
        p.FindFirstValue(Puesto) is { Length: > 0 } pu ? pu : null);
}
