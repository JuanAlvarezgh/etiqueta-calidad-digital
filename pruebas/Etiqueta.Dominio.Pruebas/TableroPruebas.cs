using Etiqueta.Dominio;
using Etiqueta.Dominio.Tablero;

namespace Etiqueta.Dominio.Pruebas;

public class TableroPruebas
{
    private static readonly DateTimeOffset Inicio = new(2026, 10, 20, 13, 55, 0, TimeSpan.FromHours(-5));

    private static HechoDefecto D(int secuencia, int minuto, string problema = "proyección de soldadura", string pieza = "LDER",
        string modelo = "Sandero", string? puesto = "puesto 3", BaseLinea base_ = BaseLinea.Soldadura) =>
        new(Guid.NewGuid(), secuencia.ToString(), secuencia, modelo, base_, problema, pieza, null, puesto, Inicio.AddMinutes(minuto));

    [Fact]
    public void El_pronostico_del_turno_descuenta_las_pausas_que_faltan()
    {
        // Turno B de 535 min, van 300: quedan 235, de ellos 30·235/535 ≈ 13,2 de pausa → 221,8 útiles.
        var p = Pronostico.DelTurno(notificados: 66, ritmoPorHora: 14, transcurridos: 300, duracion: 535);

        Assert.Equal(118, p.Valor); // 66 + 14·221,8/60 = 117,75
        Assert.Equal(116, p.Minimo); // margen = max(1, round(4·235/535)) = 2
        Assert.Equal(120, p.Maximo);
    }

    [Fact]
    public void Al_final_del_turno_el_rango_no_baja_de_uno()
    {
        var p = Pronostico.DelTurno(notificados: 117, ritmoPorHora: 14, transcurridos: 530, duracion: 535);

        Assert.Equal(1, p.Maximo - p.Valor);
    }

    [Fact]
    public void El_rango_del_pronostico_nunca_baja_de_lo_ya_notificado()
    {
        var sinCarros = Pronostico.DelTurno(notificados: 0, ritmoPorHora: 0, transcurridos: 290, duracion: 535);
        Assert.Equal(new Rango(0, 0, 2), sinCarros);

        var alFinal = Pronostico.DelTurno(notificados: 117, ritmoPorHora: 14, transcurridos: 534, duracion: 535);
        Assert.True(alFinal.Minimo >= 117);
    }

    [Fact]
    public void Los_defectos_esperados_promedian_lo_normal_y_el_ritmo_de_hoy()
    {
        // Normal del turno completo 8; hoy van 6 en la mitad del turno (ritmo de 12 para el turno).
        var e = Pronostico.DefectosRestantes(normalDelTurno: 8, hoy: 6, transcurridos: 267, duracion: 535);

        Assert.Equal(5.0, e.Esperado, 1); // 268/535 · (8 + 12)/2
        Assert.Equal(3, e.Minimo);
        Assert.Equal(7, e.Maximo);
    }

    [Fact]
    public void Con_menos_de_una_hora_de_turno_se_usa_solo_lo_normal()
    {
        var e = Pronostico.DefectosRestantes(normalDelTurno: 8, hoy: 5, transcurridos: 30, duracion: 535);

        Assert.Equal(8 * 505 / 535.0, e.Esperado, 3);
    }

    [Theory]
    [InlineData(14, 6.0, true)]  // P1: más del doble, y por azar pasaría menos de 4 veces en mil
    [InlineData(13, 5.6, true)]  // P1, primer turno: 5 en mil
    [InlineData(8, 2.0, true)]
    [InlineData(3, 1.5, false)]  // el doble, pero la diferencia es menor que 2
    [InlineData(5, 3.0, false)]  // no llega al doble
    [InlineData(4, 1.4, false)]  // casi el triple, pero con números tan chicos pasa 1 de cada 20 turnos por azar
    public void Mas_de_lo_normal_exige_el_doble_dos_de_diferencia_y_que_no_sea_azar(int hoy, double normal, bool esperado)
    {
        Assert.Equal(esperado, Alertas.MasDeLoNormal(hoy, normal));
    }

    [Theory]
    [InlineData(0, 2.0, 1.0)]
    [InlineData(1, 2.0, 0.86466)]
    [InlineData(4, 1.4, 0.05373)]
    [InlineData(14, 6.0, 0.00363)]
    public void La_probabilidad_de_cola_de_Poisson_es_correcta(int k, double lambda, double esperado)
    {
        Assert.Equal(esperado, Alertas.ProbabilidadDeAlMenos(k, lambda), 5);
    }

    [Fact]
    public void Lo_normal_se_ajusta_a_la_mezcla_de_modelos_de_hoy()
    {
        // El Duster tiene el triple de ruidos por carro. Hoy salieron más Duster: se esperan más ruidos.
        var tasas = new Dictionary<string, double> { ["Sandero"] = 0.02, ["Duster"] = 0.06 };
        var hoy = new Dictionary<string, int> { ["Sandero"] = 40, ["Duster"] = 80 };

        Assert.Equal(0.02 * 40 + 0.06 * 80, Alertas.NormalAjustado(tasas, hoy, tasaGeneral: 0.04), 6);
    }

    [Fact]
    public void Un_modelo_sin_historia_usa_la_tasa_general()
    {
        var tasas = new Dictionary<string, double> { ["Sandero"] = 0.02 };
        var hoy = new Dictionary<string, int> { ["Kwid"] = 10 };

        Assert.Equal(0.5, Alertas.NormalAjustado(tasas, hoy, tasaGeneral: 0.05), 6);
    }

    [Fact]
    public void Para_decidir_senala_el_puesto_donde_nace_la_mayoria()
    {
        var porPuesto = new Dictionary<string, int> { ["puesto 3"] = 7, ["puesto 1"] = 1, ["puesto 5"] = 1 };
        var porModelo = new Dictionary<string, int> { ["Sandero"] = 5, ["Duster"] = 4 };

        var frase = Alertas.ParaDecidir(porPuesto, porModelo, hoy: 9, normal: 3);

        Assert.Equal("decidir.puesto", frase.Codigo);
        Assert.Equal("puesto 3", frase.Datos["puesto"]);
        Assert.StartsWith("Revisar puesto 3", frase.Texto);
    }

    [Fact]
    public void Para_decidir_senala_el_modelo_si_todos_son_del_mismo()
    {
        var porPuesto = new Dictionary<string, int> { ["puesto 1"] = 2, ["puesto 2"] = 2 };
        var porModelo = new Dictionary<string, int> { ["Kwid"] = 4 };

        Assert.StartsWith("Todos son del Kwid", Alertas.ParaDecidir(porPuesto, porModelo, hoy: 4, normal: 1).Texto);
    }

    [Fact]
    public void Para_decidir_dice_que_esta_dentro_de_lo_normal()
    {
        var porPuesto = new Dictionary<string, int> { ["puesto 3"] = 3 };
        var porModelo = new Dictionary<string, int> { ["Sandero"] = 3 };

        Assert.Equal("decidir.normal", Alertas.ParaDecidir(porPuesto, porModelo, hoy: 3, normal: 2.6).Codigo);
    }

    [Fact]
    public void Tres_carros_seguidos_de_la_secuencia_con_el_mismo_problema_en_la_misma_pieza_es_repeticion()
    {
        var defectos = new[] { D(100, 10), D(101, 50), D(102, 95), D(105, 200, pieza: "PDD") };

        var r = Assert.Single(Alertas.Repeticiones(defectos));

        Assert.Equal(["100", "101", "102"], r.Cabinas);
        Assert.Equal("LDER", r.Donde);
    }

    [Fact]
    public void Tres_en_treinta_minutos_tambien_es_repeticion_y_dos_no()
    {
        Assert.Single(Alertas.Repeticiones([D(100, 0), D(140, 12), D(180, 29)]));
        Assert.Empty(Alertas.Repeticiones([D(100, 0), D(140, 12), D(180, 45)]));
    }

    [Fact]
    public void Varios_sellos_del_mismo_puesto_al_final_del_turno_es_cierre_en_lote()
    {
        // Turno B termina a las 22:50 (Inicio + 535). Tres sellos de R-S2 entre las 22:38 y las 22:44.
        var sellos = new[] { ("R-S2", Inicio.AddMinutes(523)), ("R-S2", Inicio.AddMinutes(526)), ("R-S2", Inicio.AddMinutes(529)), ("R-S1", Inicio.AddMinutes(527)) };

        var lote = Assert.Single(Alertas.CierresEnLote(sellos));

        Assert.Equal("R-S2", lote.Sello);
        Assert.Equal(3, lote.Cantidad);
    }

    [Fact]
    public void Un_rato_de_mucho_trabajo_en_mitad_del_turno_no_es_cierre_en_lote()
    {
        var sellos = Enumerable.Range(0, 4).Select(i => ("R-S1", Inicio.AddMinutes(200 + i)));

        Assert.Empty(Alertas.CierresEnLote(sellos));
    }

    [Fact]
    public void Sellos_repartidos_en_el_turno_no_son_cierre_en_lote()
    {
        var sellos = Enumerable.Range(0, 20).Select(i => ("R-S1", Inicio.AddMinutes(i * 25)));

        Assert.Empty(Alertas.CierresEnLote(sellos));
    }
}
