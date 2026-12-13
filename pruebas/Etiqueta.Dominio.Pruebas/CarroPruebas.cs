using Etiqueta.Dominio;
using static Etiqueta.Dominio.Pruebas.Personas;
using static Etiqueta.Dominio.Pruebas.Recorrido;

namespace Etiqueta.Dominio.Pruebas;

public class CarroPruebas
{
    private static readonly string[] ChequeoCompleto = [.. Reglas.ChequeoAntesDeEntregar];

    [Fact]
    public void Al_asignar_la_tarjeta_queda_en_base_rodante_con_la_identificacion_SANOP()
    {
        var r = new Recorrido();

        r.Carro.AsignarTarjeta("T-0458", Preparador(), r.Avanzar());

        Assert.Equal("T-0458", r.Carro.TarjetaActual);
        Assert.Equal(UbicacionCarro.BaseRodante, r.Carro.Ubicacion);
        Assert.Equal(Resultado.Ok, r.Carro.VoBoDe(Recuadro.Sanop)!.Resultado);
    }

    [Fact]
    public void Un_carro_no_puede_tener_dos_tarjetas()
    {
        var r = new Recorrido().EnSoldadura();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.AsignarTarjeta("T-0999", Preparador(), r.Avanzar()));
    }

    [Fact]
    public void El_primer_escaneo_en_soldadura_mueve_el_carro_a_soldadura()
    {
        var r = new Recorrido().EnSoldadura();

        Assert.Equal(UbicacionCarro.Soldadura, r.Carro.Ubicacion);
    }

    [Fact]
    public void El_VoBo_de_la_base_queda_bloqueado_con_un_solo_pendiente()
    {
        var r = new Recorrido().EnSoldadura();
        r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, LateralDerecho, "pestaña deformada", r.InspectorSoldadura, r.Avanzar());

        var (puede, motivo) = r.Carro.PuedeDarVoBo(Recuadro.Soldadura);
        var error = Assert.Throws<ReglaDeNegocioException>(() =>
            r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.InspectorSoldadura, r.Avanzar()));

        Assert.False(puede);
        Assert.Equal("carro.voboConAbiertos", motivo!.Codigo);
        Assert.Equal("1", motivo.Datos["cantidad"]);
        Assert.Equal(motivo.Texto, error.Message);
    }

    [Fact]
    public void Con_los_defectos_validados_el_VoBo_de_soldadura_manda_el_carro_al_stock_de_pintura()
    {
        var r = new Recorrido().EnSoldadura();
        r.DefectoCerradoEnSoldadura();

        r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.InspectorSoldadura, r.Avanzar());

        Assert.Equal(UbicacionCarro.StockPintura, r.Carro.Ubicacion);
        Assert.Equal("M. Castro", r.Carro.VoBoDe(Recuadro.Soldadura)!.NombreUsuario);
    }

    [Fact]
    public void Un_defecto_de_soldadura_que_llega_despues_del_VoBo_lo_deja_sin_efecto_hasta_validarlo()
    {
        // Registrado sin red en soldadura y enviado cuando el carro ya está en el stock de pintura.
        var r = new Recorrido().EnStockPintura();
        var defecto = r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, LateralDerecho, "proyección de soldadura",
            r.InspectorSoldadura, r.Avanzar());

        Assert.Null(r.Carro.VoBoDe(Recuadro.Soldadura));
        Assert.Contains(Recuadro.Soldadura, r.Carro.RecuadrosSinOk());
        Assert.False(r.Carro.PuedeDarVoBo(Recuadro.Soldadura).Puede);

        // Lo recupera y lo valida la base donde está el carro, como cualquier pendiente que viaja con él.
        r.Carro.Escanear(r.RecuperadorPintura, r.Avanzar());
        r.Carro.RecuperarDefecto(defecto.Id, r.RecuperadorPintura, r.Avanzar());
        r.Carro.ValidarDefecto(defecto.Id, r.InspectorPintura, r.Avanzar());
        // Y soldadura vuelve a dar su Vo. Bo., aunque el carro ya no esté allí.
        r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.InspectorSoldadura, r.Avanzar());

        Assert.Equal(Resultado.Ok, r.Carro.VoBoDe(Recuadro.Soldadura)!.Resultado);
    }

    [Fact]
    public void Solo_el_inspector_de_la_base_da_su_VoBo()
    {
        var r = new Recorrido().EnSoldadura();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.InspectorPintura, r.Avanzar()));
        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, r.RecuperadorSoldadura, r.Avanzar()));
    }

    [Fact]
    public void En_pintura_sin_confirmar_el_chasis_no_se_registra_ni_se_da_el_VoBo()
    {
        var r = new Recorrido().EnStockPintura();

        var registrar = Assert.Throws<ReglaDeNegocioException>(() =>
            r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Pintura, Techo, "rayón", r.InspectorPintura, r.Avanzar()));
        Assert.Contains("chasís", registrar.Message);
        Assert.False(r.Carro.PuedeDarVoBo(Recuadro.Pintura).Puede);
    }

    [Fact]
    public void Si_el_chasis_no_coincide_el_carro_sigue_sin_confirmar()
    {
        var r = new Recorrido().EnStockPintura();

        r.Carro.ConfirmarChasis(r.InspectorPintura, coincide: false, r.Avanzar());

        Assert.False(r.Carro.ChasisConfirmado);
        Assert.Equal(UbicacionCarro.StockPintura, r.Carro.Ubicacion);
    }

    [Fact]
    public void Al_confirmar_el_chasis_el_carro_entra_a_pintura()
    {
        var r = new Recorrido().EnPintura();

        Assert.True(r.Carro.ChasisConfirmado);
        Assert.Equal(UbicacionCarro.Pintura, r.Carro.Ubicacion);
    }

    [Fact]
    public void Ensamble_recupera_un_defecto_de_pintura_que_llego_pendiente_y_valida_el_inspector_de_ensamble()
    {
        var r = new Recorrido().EnPintura();
        var d = r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Pintura, Techo, "depósito de partículas", r.InspectorPintura, r.Avanzar());
        // El supervisor deja pasar el carro sin el Vo. Bo. de pintura: no hay forma por la regla normal.
        Assert.False(r.Carro.PuedeDarVoBo(Recuadro.Pintura).Puede);

        // Se simula que el carro siguió físicamente a Ensamble: la línea nunca se detiene.
        r.Carro.Escanear(r.InspectorEnsamble, r.Avanzar());
        Assert.Equal(UbicacionCarro.Ensamble, r.Carro.Ubicacion);

        r.Carro.Escanear(r.RecuperadorEnsamble, r.Avanzar());
        r.Carro.RecuperarDefecto(d.Id, r.RecuperadorEnsamble, r.Avanzar());
        r.Carro.ValidarDefecto(d.Id, r.InspectorEnsamble, r.Avanzar());

        Assert.Equal(EstadoDefecto.Validado, d.Estado);
        Assert.Equal("R-E3", d.SelloRecuperacion);
        Assert.Null(r.Carro.VoBoDe(Recuadro.Pintura));
    }

    [Fact]
    public void Un_NOK_de_un_control_final_crea_un_pendiente_para_MADC()
    {
        var r = new Recorrido().EnMadc(nok: Recuadro.Pista, anomalia: "vibración");

        var d = Assert.Single(r.Carro.Defectos, x => x.Base == BaseLinea.Madc);
        Assert.Equal(EstadoDefecto.Pendiente, d.Estado);
        Assert.Equal("pista de prueba: vibración", d.Problema);
        Assert.Equal(Resultado.Nok, r.Carro.VoBoDe(Recuadro.Pista)!.Resultado);
    }

    [Fact]
    public void Un_NOK_sin_anomalia_no_se_acepta()
    {
        var r = new Recorrido().EnControles();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.DarVoBo(Recuadro.Guaje, Resultado.Nok, null, null, r.Control, r.Avanzar()));
    }

    [Fact]
    public void Al_registrar_todos_los_controles_finales_el_carro_pasa_a_MADC()
    {
        var r = new Recorrido().EnMadc();

        Assert.Equal(UbicacionCarro.Madc, r.Carro.Ubicacion);
    }

    [Fact]
    public void La_ficha_MADC_sella_todos_los_pendientes_del_sistema()
    {
        var r = new Recorrido().EnMadc(nok: Recuadro.Rodaje, anomalia: "ABS");
        var d = r.Carro.Defectos.Single(x => x.Base == BaseLinea.Madc);

        r.Carro.RegistrarFicha(d.Ubicacion.Sistema!, new ChequeoFicha(true, true, true), ["conector"], r.RecuperadorMadc, r.Avanzar());

        Assert.Equal(EstadoDefecto.Recuperado, d.Estado);
        Assert.Equal("R-M", d.SelloRecuperacion);
        Assert.Equal(["conector"], r.Carro.Ficha.Single().PiezasIntervenidas);
    }

    [Fact]
    public void La_ficha_exige_los_tres_chequeos()
    {
        var r = new Recorrido().EnMadc(nok: Recuadro.Rodaje, anomalia: "ABS");
        var sistema = r.Carro.Defectos.Single(x => x.Base == BaseLinea.Madc).Ubicacion.Sistema!;

        Assert.Throws<ReglaDeNegocioException>(() =>
            r.Carro.RegistrarFicha(sistema, new ChequeoFicha(true, false, true), [], r.RecuperadorMadc, r.Avanzar()));
    }

    [Fact]
    public void El_VoBo_de_MADC_exige_que_no_quede_nada_abierto_de_ninguna_base()
    {
        var r = new Recorrido().EnMadc(nok: Recuadro.Pista, anomalia: "ruido");

        Assert.False(r.Carro.PuedeDarVoBo(Recuadro.Madc).Puede);

        var d = r.Carro.Defectos.Single(x => x.Base == BaseLinea.Madc);
        r.Carro.RegistrarFicha(d.Ubicacion.Sistema!, new ChequeoFicha(true, true, true), [], r.RecuperadorMadc, r.Avanzar());
        r.Carro.ValidarDefecto(d.Id, r.InspectorMadc, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Pista, Resultado.Ok, null, null, r.Control, r.Avanzar());

        Assert.True(r.Carro.PuedeDarVoBo(Recuadro.Madc).Puede);
    }

    [Fact]
    public void El_pagador_certifica_y_la_tarjeta_queda_liberada()
    {
        var r = new Recorrido().ConVoBoMadc();

        var liberada = r.Carro.Certificar(r.Pagador, ChequeoCompleto, r.Avanzar());

        Assert.Equal("T-0458", liberada);
        Assert.Null(r.Carro.TarjetaActual);
        Assert.Equal(UbicacionCarro.Certificado, r.Carro.Ubicacion);
        Assert.Equal("S. Vélez", r.Carro.Certificacion!.NombreUsuario);
    }

    [Fact]
    public void No_se_certifica_sin_el_VoBo_de_MADC()
    {
        var r = new Recorrido().EnMadc();

        var error = Assert.Throws<ReglaDeNegocioException>(() => r.Carro.Certificar(r.Pagador, ChequeoCompleto, r.Avanzar()));

        Assert.Equal("Falta el Vo. Bo. de MADC.", error.Message);
    }

    [Fact]
    public void No_se_certifica_con_pendientes()
    {
        var r = new Recorrido().ConVoBoMadc();
        r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Madc, Ubicacion.EnSistema("radio"), "no funciona", r.InspectorMadc, r.Avanzar());

        var error = Assert.Throws<ReglaDeNegocioException>(() => r.Carro.Certificar(r.Pagador, ChequeoCompleto, r.Avanzar()));

        Assert.Equal("No se puede certificar: quedan 1 pendientes.", error.Message);
    }

    [Fact]
    public void No_se_certifica_sin_el_chequeo_completo_antes_de_entregar()
    {
        var r = new Recorrido().ConVoBoMadc();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.Certificar(r.Pagador, ChequeoCompleto[..3], r.Avanzar()));
    }

    [Fact]
    public void Solo_el_pagador_final_certifica()
    {
        var r = new Recorrido().ConVoBoMadc();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.Certificar(r.InspectorMadc, ChequeoCompleto, r.Avanzar()));
    }

    [Fact]
    public void El_escaneo_en_un_puesto_de_control_no_mueve_el_carro()
    {
        // Motor y llaves se registran en Ensamble: el carro sigue allí hasta el Vo. Bo. de Ensamble.
        var r = new Recorrido().EnEnsamble();

        r.Carro.Escanear(r.Control, r.Avanzar());

        Assert.Equal(UbicacionCarro.Ensamble, r.Carro.Ubicacion);
    }

    [Fact]
    public void Un_NOK_de_control_recuperado_y_validado_en_MADC_no_impide_certificar()
    {
        var r = new Recorrido().EnMadc(nok: Recuadro.Pista, anomalia: "ruido");
        var d = r.Carro.Defectos.Single(x => x.Base == BaseLinea.Madc);
        r.Carro.RegistrarFicha(d.Ubicacion.Sistema!, new ChequeoFicha(true, true, true), [], r.RecuperadorMadc, r.Avanzar());
        r.Carro.ValidarDefecto(d.Id, r.InspectorMadc, r.Avanzar());
        r.Carro.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, r.InspectorMadc, r.Avanzar());

        var liberada = r.Carro.Certificar(r.Pagador, ChequeoCompleto, r.Avanzar());

        Assert.Equal("T-0458", liberada);
        Assert.Equal(Resultado.Nok, r.Carro.VoBoDe(Recuadro.Pista)!.Resultado);
    }

    [Fact]
    public void Un_carro_certificado_no_admite_mas_registros()
    {
        var r = new Recorrido().ConVoBoMadc();
        r.Carro.Certificar(r.Pagador, ChequeoCompleto, r.Avanzar());

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.Escanear(r.InspectorMadc, r.Avanzar()));
    }

    [Fact]
    public void Los_recuadros_que_faltan_salen_en_el_orden_de_la_hoja()
    {
        var r = new Recorrido().EnPintura();

        var faltan = r.Carro.RecuadrosSinOk();

        Assert.Equal(Recuadro.Pintura, faltan[0]);
        Assert.Equal(Recuadro.Madc, faltan[^1]);
        Assert.Equal(12, faltan.Count);
    }

    [Fact]
    public void Los_dias_en_planta_se_cuentan_desde_el_alta()
    {
        var r = new Recorrido();

        Assert.Equal(12, r.Carro.DiasEnPlanta(DateOnly.FromDateTime(Lunes.Date).AddDays(12)));
    }
}
