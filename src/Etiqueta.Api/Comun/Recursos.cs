using Microsoft.Net.Http.Headers;

namespace Etiqueta.Api.Comun;

public static class Recursos
{
    // El dibujo de piezas de la hoja: se entrega por la API, no como archivo estático.
    public static void MapearRecursos(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/recursos/dibujo-piezas", (HttpContext http) =>
            {
                var flujo = typeof(Recursos).Assembly.GetManifestResourceStream("dibujo_piezas.jpg")!;
                http.Response.Headers[HeaderNames.CacheControl] = "private, max-age=86400";
                return Results.Stream(flujo, "image/jpeg");
            })
            .WithName("DibujoPiezas").ExcludeFromDescription().RequireAuthorization();
    }
}

public sealed record ReglasDto(IReadOnlyList<string> ChequeoEntrega, int MinutosParaSellar, int SegundosParaDeshacer);

public static class EndpointsReglas
{
    // Reglas que la interfaz necesita mostrar. Viven en el dominio y se leen de aquí: una sola fuente.
    // El chequeo antes de entregar lo define calidad en administración.
    public static void MapearReglas(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet("/reglas", async (Etiqueta.Infraestructura.ContextoEtiqueta db) => new ReglasDto(
                await Administracion.EndpointsCatalogos.ActivosAsync(db, Etiqueta.Dominio.ListaCatalogo.ChequeoEntrega),
                (int)Etiqueta.Dominio.Reglas.VentanaDeEscaneo.TotalMinutes,
                (int)Etiqueta.Dominio.Reglas.VentanaDeshacer.TotalSeconds))
            .WithName("Reglas").WithTags("reglas").RequireAuthorization();
}
