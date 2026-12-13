using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

public class CuentasPruebas
{
    private static string Codigo(Action accion) => Assert.Throws<ReglaDeNegocioException>(accion).Mensaje.Codigo;

    [Fact]
    public void El_sello_es_ok_mas_iniciales_para_el_inspector_y_el_puesto_para_el_recuperador()
    {
        Assert.Equal("OK MC", Cuentas.Sello(Rol.Inspector, "MC", null));
        Assert.Equal("R-S1", Cuentas.Sello(Rol.Recuperador, "RG", "R-S1"));
        Assert.Null(Cuentas.Sello(Rol.Supervisor, "ST", null));
    }

    [Fact]
    public void Cada_rol_va_en_las_bases_donde_trabaja()
    {
        Cuentas.ValidarDatos(Rol.PagadorFinal, "S. Vélez", BaseLinea.Madc, null, "es");
        Cuentas.ValidarDatos(Rol.Supervisor, "Supervisión", null, null, "es");

        Assert.Equal("usuario.base", Codigo(() => Cuentas.ValidarDatos(Rol.Operario, "J. Pérez", BaseLinea.Madc, null, "es")));
        Assert.Equal("usuario.base", Codigo(() => Cuentas.ValidarDatos(Rol.ControlFinal, "D. Mesa", null, null, "es")));
        Assert.Equal("usuario.sinBase", Codigo(() => Cuentas.ValidarDatos(Rol.Garantia, "C. Mejía", BaseLinea.Soldadura, null, "es")));
    }

    [Fact]
    public void El_recuperador_necesita_el_codigo_de_su_puesto_porque_con_el_firma()
    {
        Cuentas.ValidarDatos(Rol.Recuperador, "R. Gómez", BaseLinea.Soldadura, "R-S1", "es");
        Assert.Equal("usuario.puestoRecuperador", Codigo(() => Cuentas.ValidarDatos(Rol.Recuperador, "R. Gómez", BaseLinea.Soldadura, null, "es")));
        Assert.Equal("usuario.puestoRecuperador", Codigo(() => Cuentas.ValidarDatos(Rol.Recuperador, "R. Gómez", BaseLinea.Soldadura, "puesto 1", "es")));
    }

    [Theory]
    [InlineData("MC", true)]
    [InlineData("ÑZ", true)]
    [InlineData("mc", false)]
    [InlineData("M", false)]
    [InlineData("MCRGX", false)]
    public void Las_iniciales_son_de_dos_a_cuatro_mayusculas(string iniciales, bool valen)
    {
        void Crear() => Cuentas.ValidarNueva("persona.nueva", iniciales, Rol.Inspector, "Persona", BaseLinea.Pintura, null, "es");
        if (valen) Crear();
        else Assert.Equal("usuario.iniciales", Codigo(Crear));
    }

    [Fact]
    public void El_usuario_va_en_minusculas_sin_espacios_y_el_idioma_es_uno_de_la_lista()
    {
        Assert.Equal("usuario.formato", Codigo(() => Cuentas.ValidarNueva("Juan Pérez", "JP", Rol.Operario, "J. Pérez", BaseLinea.Soldadura, null, "es")));
        Assert.Equal("usuario.idioma", Codigo(() => Cuentas.ValidarNueva("jperez2", "JP", Rol.Operario, "J. Pérez", BaseLinea.Soldadura, null, "de")));
        Cuentas.ValidarNueva("jperez2", "JP", Rol.Operario, "J. Pérez", BaseLinea.Soldadura, null, "fr");
    }
}
