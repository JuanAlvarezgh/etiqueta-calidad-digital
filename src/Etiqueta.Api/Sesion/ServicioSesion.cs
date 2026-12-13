using System.Security.Claims;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Etiqueta.Api.Sesion;

public sealed record ResultadoSesion(bool Exito, Mensaje? Motivo, UsuarioPlanta? Usuario, Turno? Turno, DateTimeOffset? Vence);

// Abre y cierra la sesión del turno. Es la única pieza que conoce el proveedor de identidad:
// si después se pasa a Keycloak u OIDC corporativo, se cambia esta implementación y nada más.
public interface IServicioSesion
{
    Task<ResultadoSesion> IniciarAsync(HttpContext http, string usuario, string contrasena, string idioma, string dispositivo, bool mantener = true);
    Task<ResultadoSesion> CambiarClaveAsync(HttpContext http, string actual, string nueva);
    Task CerrarAsync(HttpContext http);
    Task<bool> VerificarContrasenaAsync(ClaimsPrincipal quien, string contrasena);
}

public sealed class ServicioSesionIdentity(
    UserManager<UsuarioPlanta> usuarios,
    SignInManager<UsuarioPlanta> ingreso,
    RegistroSesiones sesiones,
    ContextoEtiqueta db,
    TimeProvider reloj) : IServicioSesion
{
    public async Task<ResultadoSesion> IniciarAsync(HttpContext http, string usuario, string contrasena, string idioma, string dispositivo, bool mantener = true)
    {
        var cuenta = await usuarios.FindByNameAsync(usuario.Trim().ToLowerInvariant());
        if (cuenta is null || !cuenta.Activo)
            return Fallo("sesion.credenciales", "Usuario o contraseña incorrectos.");

        var revision = await ingreso.CheckPasswordSignInAsync(cuenta, contrasena, lockoutOnFailure: true);
        if (revision.IsLockedOut)
            return Fallo("sesion.bloqueada", "La cuenta quedó bloqueada 5 minutos por intentos fallidos.");
        if (!revision.Succeeded)
            return Fallo("sesion.credenciales", "Usuario o contraseña incorrectos.");

        if (Cuentas.Idiomas.Contains(idioma) && cuenta.Idioma != idioma)
        {
            cuenta.Idioma = idioma;
            await usuarios.UpdateAsync(cuenta);
        }

        var ahora = reloj.GetUtcNow();
        var turno = Turnos.En(ahora);
        var vence = Turnos.FinDeSesion(ahora);
        var aparato = Aparatos.Describir(http.Request.Headers.UserAgent);
        var sesion = await sesiones.AbrirAsync(cuenta, dispositivo, aparato, http.Connection.RemoteIpAddress?.ToString(), vence);
        await FirmarAsync(http, cuenta, sesion.Id, turno, vence, sesion.Dispositivo, sesion.Aparato, mantener);
        return new(true, null, cuenta, turno, vence);
    }

    // La contraseña temporal de administración se cambia antes de trabajar. La sesión sigue siendo la misma:
    // solo se vuelve a firmar la cookie sin el aviso de cambio.
    public async Task<ResultadoSesion> CambiarClaveAsync(HttpContext http, string actual, string nueva)
    {
        var cuenta = await usuarios.GetUserAsync(http.User);
        if (cuenta is null || !cuenta.Activo) return Fallo("sesion.credenciales", "Usuario o contraseña incorrectos.");
        if (actual == nueva) return Fallo("sesion.claveIgual", "La contraseña nueva tiene que ser distinta de la actual.");

        var r = await usuarios.ChangePasswordAsync(cuenta, actual, nueva);
        if (!r.Succeeded)
        {
            return r.Errors.First().Code switch
            {
                "PasswordMismatch" => Fallo("sesion.claveActual", "La contraseña actual no es correcta."),
                "PasswordTooShort" => Fallo("sesion.claveCorta", "La contraseña nueva lleva al menos 10 caracteres."),
                "PasswordRequiresDigit" => Fallo("sesion.claveDigito", "La contraseña nueva lleva al menos un número."),
                "PasswordRequiresLower" => Fallo("sesion.claveMinuscula", "La contraseña nueva lleva al menos una letra minúscula."),
                _ => Fallo("sesion.claveInvalida", "Esa contraseña no sirve. Pruebe con otra más larga."),
            };
        }
        cuenta.DebeCambiarClave = false;
        await usuarios.UpdateAsync(cuenta);

        var sesion = Guid.Parse(http.User.FindFirstValue(Reclamos.Sesion)!);
        var abierta = await db.Sesiones.FindAsync(sesion);
        var turno = Turnos.En(reloj.GetUtcNow());
        // Se conserva lo que la persona eligió al entrar: mantener la cuenta activa o no.
        var mantener = (await http.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Properties?.IsPersistent ?? true;
        await FirmarAsync(http, cuenta, sesion, turno, abierta!.Vence, abierta.Dispositivo, abierta.Aparato, mantener);
        return new(true, null, cuenta, turno, abierta.Vence);
    }

    public async Task CerrarAsync(HttpContext http)
    {
        if (Guid.TryParse(http.User.FindFirstValue(Reclamos.Sesion), out var id))
        {
            var cerradas = await sesiones.MarcarCerradasAsync(q => q.Where(s => s.Id == id), CierreSesion.Salio, null);
            await db.SaveChangesAsync();
            await sesiones.AvisarAsync(cerradas, CierreSesion.Salio);
        }
        await http.SignOutAsync(IdentityConstants.ApplicationScheme);
    }

    public async Task<bool> VerificarContrasenaAsync(ClaimsPrincipal quien, string contrasena)
    {
        var cuenta = await usuarios.GetUserAsync(quien);
        if (cuenta is null) return false;
        var revision = await ingreso.CheckPasswordSignInAsync(cuenta, contrasena, lockoutOnFailure: true);
        return revision.Succeeded;
    }

    // La sesión vence al terminar el turno en todo caso. Persistente: la cookie sobrevive a cerrar el navegador o la app.
    private async Task FirmarAsync(HttpContext http, UsuarioPlanta cuenta, Guid sesion, Turno? turno, DateTimeOffset vence, string dispositivo, string? aparato, bool mantener)
    {
        var principal = await ingreso.CreateUserPrincipalAsync(cuenta);
        var identidad = (ClaimsIdentity)principal.Identity!;
        identidad.AddClaims(
        [
            new(Reclamos.Sesion, sesion.ToString()),
            new(Reclamos.Nombre, cuenta.Nombre),
            new(Reclamos.Iniciales, cuenta.Iniciales),
            new(ClaimTypes.Role, cuenta.Rol.ToString()),
            new(Reclamos.Base, cuenta.Base?.ToString() ?? ""),
            new(Reclamos.Puesto, cuenta.Puesto ?? ""),
            new(Reclamos.Idioma, cuenta.Idioma),
            new(Reclamos.Turno, Reclamos.ValorTurno(turno)),
            new(Reclamos.Dispositivo, dispositivo),
            new(Reclamos.Aparato, aparato ?? ""),
        ]);
        if (cuenta.DebeCambiarClave) identidad.AddClaim(new(Reclamos.CambiarClave, "1"));

        await http.SignInAsync(IdentityConstants.ApplicationScheme, principal,
            new AuthenticationProperties { IsPersistent = mantener, ExpiresUtc = vence, AllowRefresh = false });
    }

    private static ResultadoSesion Fallo(string codigo, string texto) => new(false, Mensaje.De(codigo, texto), null, null, null);
}
