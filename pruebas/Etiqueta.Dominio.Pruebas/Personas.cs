using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

// Personas de ejemplo para las pruebas. Nombres ficticios.
internal static class Personas
{
    public static readonly DateTimeOffset Lunes = new(2026, 10, 5, 8, 15, 0, TimeSpan.FromHours(-5));

    public static Usuario Inspector(string nombre = "M. Castro", string iniciales = "MC", BaseLinea base_ = BaseLinea.Soldadura)
        => new(Guid.NewGuid(), nombre, iniciales, Rol.Inspector, base_, null);

    public static Usuario Recuperador(string nombre = "R. Gómez", string iniciales = "RG", BaseLinea base_ = BaseLinea.Soldadura, string puesto = "R-S1")
        => new(Guid.NewGuid(), nombre, iniciales, Rol.Recuperador, base_, puesto);

    public static Usuario Operario(BaseLinea base_ = BaseLinea.Soldadura)
        => new(Guid.NewGuid(), "J. Pérez", "JP", Rol.Operario, base_, "puesto 3");

    public static Usuario Preparador()
        => new(Guid.NewGuid(), "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante");

    public static Usuario ControlFinal()
        => new(Guid.NewGuid(), "D. Mesa", "DM", Rol.ControlFinal, BaseLinea.ControlesFinales, null);

    public static Usuario InspectorMadc()
        => new(Guid.NewGuid(), "P. Arango", "PA", Rol.Inspector, BaseLinea.Madc, null);

    public static Usuario RecuperadorMadc()
        => new(Guid.NewGuid(), "L. Ríos", "LR", Rol.Recuperador, BaseLinea.Madc, "R-M");

    public static Usuario Supervisor()
        => new(Guid.NewGuid(), "Supervisión", "SU", Rol.Supervisor, null, null);

    public static Usuario PagadorFinal()
        => new(Guid.NewGuid(), "S. Vélez", "SV", Rol.PagadorFinal, BaseLinea.Madc, null);
}
