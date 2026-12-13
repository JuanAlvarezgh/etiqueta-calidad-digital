using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

// El secuencial con fecha (lote, posición, destino y versión) y la descripción opcional del defecto.
public class SecuencialYDescripcionPruebas
{
    private static readonly DateOnly Dia = new(2026, 10, 22);

    private static Carro CarroDeLote(int posicion = 2)
    {
        var c = new Carro("58300", "9FBKS000000058300", "Kwid", "Gris Estrella", 58300, "44058300", Dia);
        c.Programar(LoteSecuencial.Crear(Dia, "TA", "aom", " 247 ", "mex", "kwid my26  6a", 4), posicion);
        return c;
    }

    // ---------------------------------------------------------------- Secuencial

    [Fact]
    public void La_fila_del_secuencial_se_normaliza_como_en_la_hoja()
    {
        var c = CarroDeLote();

        Assert.Equal((Dia, "A", "AOM", "247", 2, 4, "MEX", "KWID MY26 6A"),
            (c.FechaProgramada!.Value, c.TurnoProgramado, c.Prefijo, c.Lote, c.PosicionLote!.Value, c.CantidadLote!.Value, c.Destino, c.VersionComercial));
    }

    [Theory]
    [InlineData("C", "AOM", "247", "MEX", "KWID", 4, "secuencial.turno")]
    [InlineData("A", "", "247", "MEX", "KWID", 4, "secuencial.prefijo")]
    [InlineData("A", "AO-M", "247", "MEX", "KWID", 4, "secuencial.prefijo")]
    [InlineData("A", "AOM", "", "MEX", "KWID", 4, "secuencial.lote")]
    [InlineData("A", "AOM", "247", "M", "KWID", 4, "secuencial.destino")]
    [InlineData("A", "AOM", "247", "MEX", " ", 4, "secuencial.version")]
    [InlineData("A", "AOM", "247", "MEX", "KWID", 0, "secuencial.cantidad")]
    [InlineData("A", "AOM", "247", "MEX", "KWID", 21, "secuencial.cantidad")]
    public void Una_fila_mal_escrita_dice_que_esta_mal(string turno, string prefijo, string lote, string destino, string version, int cantidad, string codigo)
    {
        var e = Assert.Throws<ReglaDeNegocioException>(() => LoteSecuencial.Crear(Dia, turno, prefijo, lote, destino, version, cantidad));
        Assert.Equal(codigo, e.Mensaje.Codigo);
    }

    [Fact]
    public void La_posicion_tiene_que_caber_en_el_lote()
    {
        var c = new Carro("58301", "9FBKS000000058301", "Kwid", "Gris Estrella", 58301, "44058301", Dia);
        var lote = LoteSecuencial.Crear(Dia, "A", "AOM", "247", "MEX", "KWID MY26 6A", 4);

        Assert.Equal("secuencial.posicion", Assert.Throws<ReglaDeNegocioException>(() => c.Programar(lote, 5)).Mensaje.Codigo);
        Assert.Equal("secuencial.posicion", Assert.Throws<ReglaDeNegocioException>(() => c.Programar(lote, 0)).Mensaje.Codigo);
    }

    [Theory]
    [InlineData("4X4", "Duster")]
    [InlineData("HR16 4X2", "Duster")]
    [InlineData("HR13 CVTX", "Duster")]
    [InlineData("LOGAN", "Logan")]
    [InlineData("KWID MY26 6A", "Kwid")]
    [InlineData("Sandero Life", "Sandero")]
    [InlineData("STEPWAY", "Stepway")]
    [InlineData("ARKANA", null)]
    public void El_modelo_sale_de_la_version_del_secuencial(string version, string? modelo)
    {
        Assert.Equal(modelo, Modelos.DeVersion(version));
    }

    [Fact]
    public void El_color_y_el_vin_sinteticos_son_estables_y_del_modelo()
    {
        Assert.Equal(Modelos.ColorSintetico("Duster", 58300), Modelos.ColorSintetico("Duster", 58300));
        Assert.Contains(Modelos.ColorSintetico("Duster", 58300), Modelos.Colores("Duster").Select(c => c.Color));
        Assert.Equal("9FBDS000000058300", Modelos.VinSintetico("Duster", 58300));
    }

    // ---------------------------------------------------------------- Descripción del defecto

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  rayón de 3 cm cerca de la manija  ", "rayón de 3 cm cerca de la manija")]
    public void La_descripcion_es_opcional_y_se_guarda_sin_espacios_sobrantes(string? escrita, string? guardada)
    {
        var r = new Recorrido().EnSoldadura();

        var d = r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Recorrido.LateralDerecho, "rayón", r.InspectorSoldadura, r.Avanzar(), null, escrita);

        Assert.Equal(guardada, d.Descripcion);
    }

    [Fact]
    public void La_descripcion_admite_300_caracteres_y_no_mas()
    {
        var r = new Recorrido().EnSoldadura();

        var d = r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Recorrido.LateralDerecho, "rayón", r.InspectorSoldadura, r.Avanzar(), null, new string('a', 300));
        Assert.Equal(300, d.Descripcion!.Length);

        var e = Assert.Throws<ReglaDeNegocioException>(() =>
            r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Recorrido.LateralDerecho, "rayón", r.InspectorSoldadura, r.Avanzar(), null, new string('a', 301)));
        Assert.Equal("defecto.descripcionLarga", e.Mensaje.Codigo);
    }

    [Fact]
    public void Una_hoja_sin_descripciones_conserva_la_huella_que_tenia_antes_de_existir_la_descripcion()
    {
        // Huella calculada con la versión anterior del código (sin el campo de descripción) para esta misma hoja.
        Assert.Equal("e5877fb53e2fc7969e2343c036d87e10b8ad7fa32e2d21b12f9d038f85e72e2a", HojaFija.Certificada().Huella);
    }

    [Fact]
    public void La_descripcion_entra_en_la_huella_cuando_existe()
    {
        var r = new Recorrido().EnSoldadura();
        var antes = HuellaDeHoja.Calcular(r.Carro);

        r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Recorrido.LateralDerecho, "rayón", r.InspectorSoldadura, r.Avanzar(), null, "cerca de la manija");

        Assert.NotEqual(antes, HuellaDeHoja.Calcular(r.Carro));
    }
}
