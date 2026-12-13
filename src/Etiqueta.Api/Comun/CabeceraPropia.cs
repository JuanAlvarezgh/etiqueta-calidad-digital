namespace Etiqueta.Api.Comun;

// La sesión va en una cookie. Para que un formulario de otro sitio no pueda modificar datos,
// toda petición a /api que no sea de lectura debe traer la cabecera «X-Etiqueta: 1»,
// que un navegador no envía desde otro origen sin permiso de CORS.
public sealed class CabeceraPropia(RequestDelegate siguiente)
{
    public const string Nombre = "X-Etiqueta";

    public Task InvokeAsync(HttpContext http)
    {
        var metodo = http.Request.Method;
        var lectura = HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo);
        if (!lectura && http.Request.Path.StartsWithSegments("/api") && http.Request.Headers[Nombre] != "1")
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Problema.Con(403, "comun.faltaCabecera", $"Falta la cabecera {Nombre}.", new { nombre = Nombre }).ExecuteAsync(http);
        }
        return siguiente(http);
    }
}
