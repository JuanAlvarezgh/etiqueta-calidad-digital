using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

// Una hoja certificada con todo fijo (personas, ids y horas), para comparar huellas entre versiones del código.
internal static class HojaFija
{
    private static Usuario U(int n, string nombre, string ini, Rol rol, BaseLinea? b, string? puesto = null) =>
        new(new Guid($"00000000-0000-0000-0000-{n:D12}"), nombre, ini, rol, b, puesto);

    public static Carro Certificada()
    {
        var t = new DateTimeOffset(2026, 10, 5, 8, 0, 0, TimeSpan.FromHours(-5));
        DateTimeOffset H() => t = t.AddMinutes(3);
        var preparador = U(1, "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante");
        var inspS = U(2, "M. Castro", "MC", Rol.Inspector, BaseLinea.Soldadura);
        var recS = U(3, "R. Gómez", "RG", Rol.Recuperador, BaseLinea.Soldadura, "R-S1");
        var inspP = U(4, "E. Torres", "ET", Rol.Inspector, BaseLinea.Pintura);
        var inspE = U(5, "L. Muñoz", "LM", Rol.Inspector, BaseLinea.Ensamble);
        var control = U(6, "D. Mesa", "DM", Rol.ControlFinal, BaseLinea.ControlesFinales);
        var inspM = U(7, "P. Arango", "PA", Rol.Inspector, BaseLinea.Madc);
        var pagador = U(8, "S. Vélez", "SV", Rol.PagadorFinal, BaseLinea.Madc);

        var c = new Carro("58214", "9FBXK4472", "Sandero", "Gris Estrella", 58214, "4471903", new DateOnly(2026, 10, 5));
        c.AsignarTarjeta("T-0458", preparador, H());
        c.Escanear(inspS, H());
        var d = c.RegistrarDefecto(new Guid("11111111-1111-1111-1111-111111111111"), BaseLinea.Soldadura, Ubicacion.EnPieza("LDER", "2B"),
            "proyección de soldadura", inspS, H(), "puesto 3");
        c.Escanear(recS, H());
        c.RecuperarDefecto(d.Id, recS, H());
        c.ValidarDefecto(d.Id, inspS, H());
        c.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, inspS, H());
        c.ConfirmarChasis(inspP, true, H());
        c.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, inspP, H());
        c.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-1", control, H());
        c.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A", control, H());
        c.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, inspE, H());
        foreach (var r in Recuadros.ControlesFinales) c.DarVoBo(r, Resultado.Ok, null, null, control, H());
        c.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, inspM, H());
        c.Certificar(pagador, [.. Reglas.ChequeoAntesDeEntregar], H());
        return c;
    }
}
