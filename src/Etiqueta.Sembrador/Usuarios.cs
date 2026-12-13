using System.Security.Cryptography;
using System.Text;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Identity;

namespace Etiqueta.Sembrador;

// Usuarios de prueba con nombres ficticios. Algunos llevan ñ y diéresis a propósito:
// la hoja impresa por el sistema actual pierde la ñ y esta demo debe mostrar que ya no pasa.
public static class Usuarios
{
    private sealed record Persona(string Usuario, string Nombre, string Iniciales, Rol Rol, BaseLinea? Base, string? Puesto);

    private static readonly Persona[] Personas =
    [
        new("atorres", "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante"),
        new("jperez", "J. Pérez", "JP", Rol.Operario, BaseLinea.Soldadura, "puesto 3"),
        new("mcastro", "M. Castro", "MC", Rol.Inspector, BaseLinea.Soldadura, "punto 2 de 3"),
        new("etorres", "E. Torres", "ET", Rol.Inspector, BaseLinea.Pintura, "puesto 1 de 2"),
        new("lmunoz", "L. Muñoz", "LM", Rol.Inspector, BaseLinea.Ensamble, "puesto 4 de 7"),
        new("rgomez", "R. Gómez", "RG", Rol.Recuperador, BaseLinea.Soldadura, "R-S1"),
        new("nzapata", "N. Zapata", "NZ", Rol.Recuperador, BaseLinea.Soldadura, "R-S2"),
        new("cguiza", "C. Güiza", "CG", Rol.Recuperador, BaseLinea.Pintura, "R-P1"),
        new("apena", "A. Peña", "AP", Rol.Recuperador, BaseLinea.Ensamble, "R-E3"),
        // Controles finales: una persona por puesto, que firma su recuadro, y D. Mesa de relevo para cualquiera.
        new("jvargas", "J. Vargas", "JV", Rol.ControlFinal, BaseLinea.ControlesFinales, "n.º de motor · llaves"),
        new("sruiz", "S. Ruiz", "SR", Rol.ControlFinal, BaseLinea.ControlesFinales, "PEV"),
        new("ocardona", "O. Cardona", "OC", Rol.ControlFinal, BaseLinea.ControlesFinales, "alineación"),
        new("hrestrepo", "H. Restrepo", "HR", Rol.ControlFinal, BaseLinea.ControlesFinales, "banco de rodaje"),
        new("mibanez", "M. Ibáñez", "MI", Rol.ControlFinal, BaseLinea.ControlesFinales, "pista de prueba"),
        new("fpatino", "F. Patiño", "FP", Rol.ControlFinal, BaseLinea.ControlesFinales, "guaje"),
        new("yosorio", "Y. Osorio", "YO", Rol.ControlFinal, BaseLinea.ControlesFinales, "PESD"),
        new("kmontoya", "K. Montoya", "KM", Rol.ControlFinal, BaseLinea.ControlesFinales, "planes de vigilancia"),
        new("dmesa", "D. Mesa", "DM", Rol.ControlFinal, BaseLinea.ControlesFinales, null),
        new("lrios", "L. Ríos", "LR", Rol.Recuperador, BaseLinea.Madc, "R-M"),
        new("parango", "P. Arango", "PA", Rol.Inspector, BaseLinea.Madc, null),
        new("svelez", "S. Vélez", "SV", Rol.PagadorFinal, BaseLinea.Madc, null),
        new("supervision.turno", "Supervisión de turno", "ST", Rol.Supervisor, null, null),
        new("cmejia", "C. Mejía", "CM", Rol.Garantia, null, null),
        new("admin.ti", "Administración TI", "TI", Rol.Administrador, null, null),
    ];

    // Con una contraseña dada (CLAVE_PRUEBAS) se reutiliza la de otra base, para que la local y la de pruebas
    // en la nube compartan la misma; si no, se genera una nueva.
    public static async Task SembrarAsync(UserManager<UsuarioPlanta> usuarios, string rutaDocumento, string? contrasenaDada = null)
    {
        var contrasena = string.IsNullOrWhiteSpace(contrasenaDada) ? GenerarContrasena() : contrasenaDada;
        foreach (var p in Personas)
        {
            var cuenta = await usuarios.FindByNameAsync(p.Usuario);
            if (cuenta is null)
            {
                cuenta = new UsuarioPlanta
                {
                    Id = Guid.CreateVersion7(), UserName = p.Usuario, Nombre = p.Nombre, Iniciales = p.Iniciales,
                    Rol = p.Rol, Base = p.Base, Puesto = p.Puesto,
                };
                Exigir(await usuarios.CreateAsync(cuenta, contrasena), p.Usuario);
            }
            else
            {
                cuenta.Nombre = p.Nombre; cuenta.Iniciales = p.Iniciales; cuenta.Rol = p.Rol; cuenta.Base = p.Base; cuenta.Puesto = p.Puesto;
                Exigir(await usuarios.UpdateAsync(cuenta), p.Usuario);
                var token = await usuarios.GeneratePasswordResetTokenAsync(cuenta);
                Exigir(await usuarios.ResetPasswordAsync(cuenta, token, contrasena), p.Usuario);
            }
        }

        EscribirDocumento(rutaDocumento, contrasena);
        Console.WriteLine($"{Personas.Length} usuarios listos. Contraseña en {rutaDocumento}");
    }

    private static void EscribirDocumento(string ruta, string contrasena)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Usuarios de prueba");
        sb.AppendLine();
        sb.AppendLine("Datos sintéticos. Los genera el sembrador y cambian cada vez que se corre. No se versiona.");
        sb.AppendLine();
        sb.AppendLine($"Contraseña de todos: `{contrasena}`");
        sb.AppendLine();
        sb.AppendLine("| usuario | nombre | rol | base | puesto o sello |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var p in Personas)
            sb.AppendLine($"| {p.Usuario} | {p.Nombre} | {p.Rol} | {p.Base?.ToString() ?? "—"} | {p.Puesto ?? "—"} |");
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
    }

    private static string GenerarContrasena()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyz23456789";
        return string.Create(14, letras, (destino, l) =>
        {
            for (var i = 0; i < destino.Length; i++) destino[i] = l[RandomNumberGenerator.GetInt32(l.Length)];
        });
    }

    private static void Exigir(IdentityResult r, string usuario)
    {
        if (!r.Succeeded) throw new InvalidOperationException($"{usuario}: {string.Join("; ", r.Errors.Select(e => e.Description))}");
    }
}
