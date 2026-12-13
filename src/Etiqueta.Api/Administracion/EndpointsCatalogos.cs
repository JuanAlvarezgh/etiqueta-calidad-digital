using Etiqueta.Api.Comun;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Administracion;

public sealed record ValorCatalogoDto(string Texto, string? Pt, string? En, string? Ko, string? Fr);
public sealed record ListaCatalogoDto(ListaCatalogo Lista, IReadOnlyList<ValorCatalogoDto> Valores);

// Las listas vigentes, para las pantallas de la línea. Cada valor trae sus traducciones: la app las usa
// para mostrarlo en el idioma de la persona y guarda el texto en español.
public static class EndpointsCatalogos
{
    public static void MapearCatalogos(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/catalogos", async (ContextoEtiqueta db) =>
            {
                var activos = await db.ValoresCatalogo.AsNoTracking().Where(v => v.Activo)
                    .OrderBy(v => v.Lista).ThenBy(v => v.Orden).ToListAsync();
                return activos.GroupBy(v => v.Lista)
                    .Select(g => new ListaCatalogoDto(g.Key, g.Select(v => new ValorCatalogoDto(v.Texto, v.Pt, v.En, v.Ko, v.Fr)).ToList()))
                    .ToList();
            })
            .WithTags("catalogos").WithName("Catalogos").RequireAuthorization();
    }

    // Lo que hay que marcar antes de entregar, en el orden que definió calidad.
    public static Task<List<string>> ActivosAsync(ContextoEtiqueta db, ListaCatalogo lista) =>
        db.ValoresCatalogo.AsNoTracking().Where(v => v.Lista == lista && v.Activo).OrderBy(v => v.Orden).Select(v => v.Texto).ToListAsync();
}
