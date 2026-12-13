using System.Security.Claims;
using Etiqueta.Api.Comun;
using Etiqueta.Dominio;

namespace Etiqueta.Api.Sesion;

// Mantener: la sesión sigue aunque se cierre el navegador o la app, hasta que termina el turno. Sin marcarla,
// se cierra al cerrar el navegador. Una app vieja que no lo envía conserva el comportamiento de antes (se mantiene).
public sealed record PeticionSesion(string Usuario, string Contrasena, string Idioma, string Dispositivo, bool? Mantener = null);

public sealed record PeticionClave(string Actual, string Nueva);

public sealed record TurnoDto(string? Id, DateTimeOffset? Inicio, DateTimeOffset? Fin);

public sealed record SesionDto(
    string Usuario, string Nombre, string Iniciales, string Rol, string? Base, string? Puesto,
    string Idioma, TurnoDto Turno, DateTimeOffset Vence, bool DebeCambiarClave);

public static class EndpointsSesion
{
    public static void MapearSesion(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/turno", (TimeProvider reloj) => ATurnoDto(Turnos.En(reloj.GetUtcNow())))
            .WithName("TurnoActual").AllowAnonymous();

        var sesion = rutas.MapGroup("/sesion").WithTags("sesion");

        sesion.MapPost("", async (PeticionSesion p, IServicioSesion servicio, HttpContext http) =>
            {
                if (string.IsNullOrWhiteSpace(p.Usuario) || string.IsNullOrEmpty(p.Contrasena))
                    return Problema.Con(400, "sesion.faltanDatos", "Escriba su usuario y su contraseña.");

                var r = await servicio.IniciarAsync(http, p.Usuario, p.Contrasena, p.Idioma, p.Dispositivo, p.Mantener ?? true);
                if (!r.Exito) return Problema.Con(401, r.Motivo!);

                var u = r.Usuario!;
                return Results.Ok(Dto(r));
            })
            .WithName("IniciarSesion").AllowAnonymous().RequireRateLimiting("ingreso")
            .Produces<SesionDto>().ProducesProblem(401);

        sesion.MapGet("", (ClaimsPrincipal p, HttpContext http, TimeProvider reloj) =>
            {
                var vence = http.Features.Get<Microsoft.AspNetCore.Authentication.IAuthenticateResultFeature>()
                    ?.AuthenticateResult?.Properties?.ExpiresUtc ?? Turnos.FinDeSesion(reloj.GetUtcNow());
                return Results.Ok(new SesionDto(p.Identity!.Name!, p.FindFirstValue(Reclamos.Nombre)!, p.FindFirstValue(Reclamos.Iniciales)!,
                    p.FindFirstValue(ClaimTypes.Role)!, Vacio(p.FindFirstValue(Reclamos.Base)), Vacio(p.FindFirstValue(Reclamos.Puesto)),
                    p.FindFirstValue(Reclamos.Idioma)!, ATurnoDto(Turnos.En(reloj.GetUtcNow())), vence, p.HasClaim(Reclamos.CambiarClave, "1")));
            })
            .WithName("SesionActual").RequireAuthorization().Produces<SesionDto>().ProducesProblem(401);

        sesion.MapPost("/clave", async (PeticionClave p, IServicioSesion servicio, HttpContext http) =>
            {
                var r = await servicio.CambiarClaveAsync(http, p.Actual ?? "", p.Nueva ?? "");
                return r.Exito ? Results.Ok(Dto(r)) : Problema.Con(422, r.Motivo!);
            })
            .WithName("CambiarClave").RequireAuthorization().Produces<SesionDto>().ProducesProblem(422);

        sesion.MapDelete("", async (IServicioSesion servicio, HttpContext http) =>
            {
                await servicio.CerrarAsync(http);
                return Results.NoContent();
            })
            .WithName("CerrarSesion").RequireAuthorization();
    }

    private static TurnoDto ATurnoDto(Turno? t) => new(t?.Id, t?.Inicio, t?.Fin);

    private static SesionDto Dto(ResultadoSesion r)
    {
        var u = r.Usuario!;
        return new SesionDto(u.UserName!, u.Nombre, u.Iniciales, u.Rol.ToString(), u.Base?.ToString(), u.Puesto, u.Idioma,
            ATurnoDto(r.Turno), r.Vence!.Value, u.DebeCambiarClave);
    }

    private static string? Vacio(string? s) => string.IsNullOrEmpty(s) ? null : s;
}
