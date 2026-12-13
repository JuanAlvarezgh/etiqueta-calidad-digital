using Etiqueta.Dominio;

namespace Etiqueta.Api.Comun;

// Matriz de permisos del lado del servidor. El dominio vuelve a validar cada regla:
// la interfaz solo esconde botones, nunca es la que protege.
public static class Roles
{
    public static readonly Rol[] Linea =
        [Rol.Preparador, Rol.Operario, Rol.Inspector, Rol.Recuperador, Rol.ControlFinal, Rol.PagadorFinal, Rol.Supervisor];

    public static TBuilder Para<TBuilder>(this TBuilder b, params Rol[] roles) where TBuilder : IEndpointConventionBuilder =>
        b.RequireAuthorization(p => p.RequireRole(roles.Select(r => r.ToString())));
}
