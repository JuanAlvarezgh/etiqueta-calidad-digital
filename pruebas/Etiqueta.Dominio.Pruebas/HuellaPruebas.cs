using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

public class HuellaPruebas
{
    private static Carro Certificado()
    {
        var r = new Recorrido().EnSoldadura();
        r.DefectoCerradoEnSoldadura();
        r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.InspectorSoldadura, r.Avanzar());
        r.Carro.ConfirmarChasis(r.InspectorPintura, true, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, r.InspectorPintura, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-1", r.Control, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A", r.Control, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, r.InspectorEnsamble, r.Avanzar());
        foreach (var c in Recuadros.ControlesFinales) r.Carro.DarVoBo(c, Resultado.Ok, null, null, r.Control, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, r.InspectorMadc, r.Avanzar());
        r.Carro.Certificar(r.Pagador, [.. Reglas.ChequeoAntesDeEntregar], r.Avanzar());
        return r.Carro;
    }

    [Fact]
    public void Al_certificar_queda_la_huella_de_la_hoja_y_se_puede_verificar()
    {
        var carro = Certificado();

        Assert.Matches("^[0-9a-f]{64}$", carro.Huella);
        Assert.True(carro.HojaIntegra());
    }

    [Fact]
    public void Un_carro_sin_certificar_no_tiene_huella()
    {
        var carro = new Recorrido().EnSoldadura().Carro;

        Assert.Null(carro.Huella);
        Assert.False(carro.HojaIntegra());
    }

    [Fact]
    public void La_huella_es_la_misma_para_el_mismo_contenido_y_cambia_si_cambia_algo()
    {
        var a = HuellaDeHoja.Calcular(Certificado());
        var b = HuellaDeHoja.Calcular(Certificado());

        // Dos carros con el mismo recorrido pero distintas personas (otros Id): huellas distintas.
        Assert.NotEqual(a, b);
        var carro = Certificado();
        Assert.Equal(HuellaDeHoja.Calcular(carro), HuellaDeHoja.Calcular(carro));
    }

    [Fact]
    public void La_huella_no_depende_de_la_precision_por_debajo_del_microsegundo()
    {
        // PostgreSQL guarda microsegundos: la huella se calcula con esa misma precisión
        // para que al leer el carro de la base se obtenga exactamente la misma.
        var t = new DateTimeOffset(2026, 10, 20, 8, 15, 0, TimeSpan.FromHours(-5)).AddTicks(1234567);

        Assert.Equal(HuellaDeHoja.Instante(t), HuellaDeHoja.Instante(t.AddTicks(-7)));
        Assert.Equal("2026-10-20T13:15:00.123456Z", HuellaDeHoja.Instante(t));
    }
}
