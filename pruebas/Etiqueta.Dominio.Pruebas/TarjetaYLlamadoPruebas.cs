using Etiqueta.Dominio;
using static Etiqueta.Dominio.Pruebas.Personas;

namespace Etiqueta.Dominio.Pruebas;

public class TarjetaPruebas
{
    [Theory]
    [InlineData("T-457")]
    [InlineData("X-0457")]
    [InlineData("")]
    public void El_numero_debe_tener_el_formato_T_y_cuatro_digitos(string numero)
    {
        Assert.Throws<ReglaDeNegocioException>(() => new Tarjeta(numero, null));
    }

    [Theory]
    [InlineData("04A2B3C4D5E6F7", "04A2B3C4D5E6F7")]
    [InlineData("04:a2:b3:c4:d5:e6:f7", "04A2B3C4D5E6F7")]
    [InlineData(" 04 a2 b3 c4 ", "04A2B3C4")]
    public void El_chip_se_guarda_en_mayuscula_y_sin_separadores(string leido, string guardado)
    {
        var t = new Tarjeta("T-0901", null);

        t.RegistrarChip(leido);

        Assert.Equal(guardado, t.UidNfc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("04A2")]
    [InlineData("04A2B3C4D5E6G7")]
    [InlineData("https://etiqueta.example.com/t/T-0901")]
    public void Lo_que_no_es_un_numero_de_serie_de_chip_se_rechaza(string chip)
    {
        var t = new Tarjeta("T-0901", null);

        var e = Assert.Throws<ReglaDeNegocioException>(() => t.RegistrarChip(chip));

        Assert.Equal("tarjeta.chipFormato", e.Mensaje.Codigo);
        Assert.Null(t.UidNfc);
    }

    [Fact]
    public void Un_chip_nuevo_reemplaza_al_anterior_sin_tocar_el_carro_de_la_tarjeta()
    {
        var t = new Tarjeta("T-0901", "04A2B3C4D5E6F7");
        t.Asignar("58213", Lunes);

        t.RegistrarChip("04FFEEDDCCBBAA");

        Assert.Equal("04FFEEDDCCBBAA", t.UidNfc);
        Assert.Equal(EstadoTarjeta.Asignada, t.Estado);
        Assert.Equal("58213", t.CabinaActual);
    }

    [Fact]
    public void Una_tarjeta_libre_se_asigna_y_al_liberarse_cierra_la_asignacion()
    {
        var t = new Tarjeta("T-0457", "04A1B2C3D4E5F6");

        t.Asignar("58213", Lunes);
        Assert.Equal(EstadoTarjeta.Asignada, t.Estado);
        Assert.Equal("58213", t.CabinaActual);

        t.Liberar(Lunes.AddDays(2));
        Assert.Equal(EstadoTarjeta.Libre, t.Estado);
        Assert.Null(t.CabinaActual);
        Assert.Equal(Lunes.AddDays(2), t.Asignaciones.Single().Hasta);
    }

    [Fact]
    public void Una_tarjeta_asignada_no_se_reasigna()
    {
        var t = new Tarjeta("T-0457", null);
        t.Asignar("58213", Lunes);

        var error = Assert.Throws<ReglaDeNegocioException>(() => t.Asignar("58214", Lunes.AddMinutes(1)));

        Assert.Contains("58213", error.Message);
    }

    [Fact]
    public void Sin_lecturas_por_tres_dias_se_marca_perdida()
    {
        var t = new Tarjeta("T-0391", null);
        t.Asignar("58150", Lunes);

        Assert.False(t.MarcarPerdidaSiNoSeLee(Lunes.AddDays(2), TimeSpan.FromDays(3)));
        t.RegistrarLectura(Lunes.AddDays(2));
        Assert.False(t.MarcarPerdidaSiNoSeLee(Lunes.AddDays(4), TimeSpan.FromDays(3)));
        Assert.True(t.MarcarPerdidaSiNoSeLee(Lunes.AddDays(5).AddMinutes(1), TimeSpan.FromDays(3)));
        Assert.Equal(EstadoTarjeta.Perdida, t.Estado);
    }

    [Fact]
    public void Al_reemplazar_la_nueva_queda_con_el_mismo_carro()
    {
        var vieja = new Tarjeta("T-0391", null);
        var nueva = new Tarjeta("T-0500", null);
        vieja.Asignar("58150", Lunes);
        vieja.MarcarPerdidaSiNoSeLee(Lunes.AddDays(4), TimeSpan.FromDays(3));

        var cabina = Tarjeta.Reemplazar(vieja, nueva, Lunes.AddDays(4));

        Assert.Equal("58150", cabina);
        Assert.Equal(EstadoTarjeta.Perdida, vieja.Estado);
        Assert.Equal(EstadoTarjeta.Asignada, nueva.Estado);
        Assert.Equal("58150", nueva.CabinaActual);
    }

    [Fact]
    public void Una_tarjeta_danada_sale_de_circulacion()
    {
        var t = new Tarjeta("T-0457", null);

        t.MarcarDanada(Lunes);

        Assert.Equal(EstadoTarjeta.Danada, t.Estado);
        Assert.Throws<ReglaDeNegocioException>(() => t.Asignar("58213", Lunes.AddMinutes(1)));
    }
}

public class LlamadoPruebas
{
    [Fact]
    public void El_operario_llama_y_lo_atiende_el_inspector_de_su_base()
    {
        var l = Llamado.Crear(Guid.NewGuid(), Operario(), "58214", "proyección de soldadura · LDER", Lunes);
        Assert.Equal(EstadoLlamado.Abierto, l.Estado);
        Assert.Equal(BaseLinea.Soldadura, l.Base);

        l.Atender(Inspector(), Lunes.AddMinutes(4));

        Assert.Equal(EstadoLlamado.Atendido, l.Estado);
        Assert.Equal(4, l.MinutosDeEspera);
    }

    [Fact]
    public void Un_inspector_de_otra_base_no_atiende_pero_el_supervisor_si()
    {
        var l = Llamado.Crear(Guid.NewGuid(), Operario(), null, "otro: avisar al supervisor", Lunes);

        Assert.Throws<ReglaDeNegocioException>(() => l.Atender(Inspector(base_: BaseLinea.Pintura), Lunes.AddMinutes(1)));
        l.Atender(Supervisor(), Lunes.AddMinutes(2));
        Assert.Throws<ReglaDeNegocioException>(() => l.Atender(Supervisor(), Lunes.AddMinutes(3)));
    }

    [Fact]
    public void Al_atender_dos_veces_el_llamado_indica_quien_y_cuando_lo_atendio()
    {
        var l = Llamado.Crear(Guid.NewGuid(), Operario(), null, "otro: avisar al supervisor", Lunes);
        l.Atender(Supervisor(), Lunes.AddMinutes(2));

        var error = Assert.Throws<ReglaDeNegocioException>(() => l.Atender(Supervisor(), Lunes.AddMinutes(3)));

        Assert.Equal(Supervisor().Nombre, error.Mensaje.Datos["nombre"]);
        Assert.Equal(Lunes.AddMinutes(2).ToString("O"), error.Mensaje.Datos["hora"]);
    }

    [Fact]
    public void El_pagador_final_no_llama_al_supervisor()
    {
        Assert.Throws<ReglaDeNegocioException>(() => Llamado.Crear(Guid.NewGuid(), PagadorFinal(), null, "x", Lunes));
    }
}

public class ReglasPruebas
{
    [Theory]
    [InlineData(0, CargaBateria.UnMinuto)]
    [InlineData(6, CargaBateria.UnMinuto)]
    [InlineData(7, CargaBateria.TreintaMinutos)]
    [InlineData(30, CargaBateria.TreintaMinutos)]
    [InlineData(31, CargaBateria.OchoHoras)]
    [InlineData(90, CargaBateria.OchoHoras)]
    [InlineData(91, CargaBateria.CambioDeBateria)]
    public void La_carga_de_la_bateria_depende_de_los_dias_en_planta(int dias, CargaBateria esperada)
    {
        Assert.Equal(esperada, Reglas.Bateria(dias));
    }
}
