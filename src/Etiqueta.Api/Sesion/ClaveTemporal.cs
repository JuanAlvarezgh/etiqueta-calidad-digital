using Etiqueta.Api.Comun;

namespace Etiqueta.Api.Sesion;

// Con la contraseña temporal que dio administración solo se puede ver la sesión, cambiar la contraseña o salir.
// Nada de la línea se firma con una clave que conoce otra persona.
public sealed class ClaveTemporal(RequestDelegate siguiente)
{
    public Task InvokeAsync(HttpContext http)
    {
        if (http.User.HasClaim(Reclamos.CambiarClave, "1") && http.Request.Path.StartsWithSegments("/api") && !Permitida(http.Request))
        {
            return Problema.Con(403, "sesion.debeCambiarClave", "Cambie la contraseña temporal antes de seguir.").ExecuteAsync(http);
        }
        return siguiente(http);
    }

    private static bool Permitida(HttpRequest r) =>
        r.Path.Equals("/api/sesion", StringComparison.OrdinalIgnoreCase) && (HttpMethods.IsGet(r.Method) || HttpMethods.IsDelete(r.Method))
        || r.Path.Equals("/api/sesion/clave", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(r.Method)
        || r.Path.Equals("/api/turno", StringComparison.OrdinalIgnoreCase);
}
