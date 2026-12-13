using System.Text.RegularExpressions;

namespace Etiqueta.Dominio;

// Reglas de las cuentas de la planta. Cada persona tiene un rol y un solo sello: el inspector firma
// «OK + iniciales» y el recuperador con el código de su puesto. Dos personas activas no comparten sello.
// Usuario, rol e iniciales no cambian después de crear la cuenta: son la firma de lo que ya hizo.
public static partial class Cuentas
{
    public static readonly IReadOnlyList<string> Idiomas = ["es", "pt", "ko", "en", "fr"];

    public static IReadOnlyList<BaseLinea> BasesDe(Rol rol) => rol switch
    {
        Rol.Preparador => [BaseLinea.Soldadura],
        Rol.Operario => [BaseLinea.Soldadura, BaseLinea.Pintura, BaseLinea.Ensamble],
        Rol.Inspector or Rol.Recuperador => [BaseLinea.Soldadura, BaseLinea.Pintura, BaseLinea.Ensamble, BaseLinea.Madc],
        Rol.ControlFinal => [BaseLinea.ControlesFinales],
        Rol.PagadorFinal => [BaseLinea.Madc],
        _ => [],
    };

    // El sello con el que firma la persona. Los demás roles no sellan defectos.
    public static string? Sello(Rol rol, string iniciales, string? puesto) => rol switch
    {
        Rol.Inspector => $"OK {iniciales}",
        Rol.Recuperador => puesto,
        _ => null,
    };

    public static void ValidarNueva(string usuario, string iniciales, Rol rol, string nombre, BaseLinea? base_, string? puesto, string idioma)
    {
        if (!FormatoUsuario().IsMatch(usuario))
            throw new ReglaDeNegocioException("usuario.formato", "El usuario lleva de 3 a 40 letras minúsculas, números, punto, guion o guion bajo.");
        if (!FormatoIniciales().IsMatch(iniciales))
            throw new ReglaDeNegocioException("usuario.iniciales", "Las iniciales son de 2 a 4 letras mayúsculas.");
        ValidarDatos(rol, nombre, base_, puesto, idioma);
    }

    public static void ValidarDatos(Rol rol, string nombre, BaseLinea? base_, string? puesto, string idioma)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > 120)
            throw new ReglaDeNegocioException("usuario.nombre", "Escriba el nombre (hasta 120 letras).");
        var bases = BasesDe(rol);
        if (bases.Count == 0 && base_ is not null)
            throw new ReglaDeNegocioException("usuario.sinBase", "Este rol no pertenece a una base.", new { rol });
        if (bases.Count > 0 && (base_ is null || !bases.Contains(base_.Value)))
            throw new ReglaDeNegocioException("usuario.base", "Elija una base válida para el rol.", new { rol });
        if (rol == Rol.Recuperador && (puesto is null || !FormatoPuestoRecuperador().IsMatch(puesto)))
            throw new ReglaDeNegocioException("usuario.puestoRecuperador", "El recuperador firma con el código de su puesto, por ejemplo R-S1.");
        if (puesto is { Length: > 30 })
            throw new ReglaDeNegocioException("usuario.puesto", "El puesto lleva hasta 30 letras.");
        if (!Idiomas.Contains(idioma))
            throw new ReglaDeNegocioException("usuario.idioma", "Elija un idioma de la lista.");
    }

    [GeneratedRegex("^[a-z0-9._-]{3,40}$")]
    private static partial Regex FormatoUsuario();

    [GeneratedRegex("^[A-ZÑ]{2,4}$")]
    private static partial Regex FormatoIniciales();

    [GeneratedRegex("^R-[A-Z0-9]{1,4}$")]
    private static partial Regex FormatoPuestoRecuperador();
}
