using Etiqueta.Dominio;
using static Etiqueta.Dominio.Pruebas.Personas;
using static Etiqueta.Dominio.Pruebas.Recorrido;

namespace Etiqueta.Dominio.Pruebas;

public class DefectoPruebas
{
    private readonly Recorrido r = new Recorrido().EnSoldadura();

    private Defecto Registrar(Usuario quien) =>
        r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, LateralDerecho, "proyección de soldadura", quien, r.Avanzar());

    private Defecto Recuperado()
    {
        var d = Registrar(r.InspectorSoldadura);
        r.Carro.Escanear(r.RecuperadorSoldadura, r.Avanzar());
        r.Carro.RecuperarDefecto(d.Id, r.RecuperadorSoldadura, r.Avanzar());
        return d;
    }

    [Fact]
    public void El_defecto_que_registra_el_inspector_queda_pendiente()
    {
        Assert.Equal(EstadoDefecto.Pendiente, Registrar(r.InspectorSoldadura).Estado);
    }

    [Fact]
    public void El_reporte_del_operario_queda_por_confirmar_hasta_que_lo_confirma_el_inspector()
    {
        var d = Registrar(Operario());
        Assert.Equal(EstadoDefecto.Reportado, d.Estado);

        r.Carro.ConfirmarReporte(d.Id, r.InspectorSoldadura, r.Avanzar());

        Assert.Equal(EstadoDefecto.Pendiente, d.Estado);
    }

    [Fact]
    public void El_inspector_descarta_un_reporte_con_motivo_y_queda_anulado()
    {
        var d = Registrar(Operario());

        r.Carro.DescartarReporte(d.Id, r.InspectorSoldadura, "no es un defecto", r.Avanzar());

        Assert.Equal(EstadoDefecto.Anulado, d.Estado);
        Assert.Equal("no es un defecto", d.Historial[^1].Detalle);
    }

    [Fact]
    public void Un_inspector_de_otra_base_no_registra_en_soldadura()
    {
        Assert.Throws<ReglaDeNegocioException>(() => Registrar(r.InspectorPintura));
    }

    [Fact]
    public void Al_recuperar_queda_el_sello_redondo_con_las_iniciales_del_puesto()
    {
        var d = Recuperado();

        Assert.Equal(EstadoDefecto.Recuperado, d.Estado);
        Assert.Equal("R-S1", d.SelloRecuperacion);
    }

    [Fact]
    public void Sin_escanear_el_carro_en_los_ultimos_30_minutos_no_se_puede_sellar()
    {
        var d = Registrar(r.InspectorSoldadura);
        r.Carro.Escanear(r.RecuperadorSoldadura, r.Avanzar());
        r.Avanzar(31);

        var error = Assert.Throws<ReglaDeNegocioException>(() => r.Carro.RecuperarDefecto(d.Id, r.RecuperadorSoldadura, r.Hora));

        Assert.Contains("Escanee", error.Message);
    }

    [Fact]
    public void Al_validar_queda_el_sello_cuadrado_OK_con_las_iniciales_del_inspector()
    {
        var d = Recuperado();

        r.Carro.ValidarDefecto(d.Id, Inspector(iniciales: "ET"), r.Avanzar());

        Assert.Equal(EstadoDefecto.Validado, d.Estado);
        Assert.Equal("OK ET", d.SelloValidacion);
    }

    [Fact]
    public void Quien_recupera_no_puede_validar_lo_suyo()
    {
        // Caso imposible por roles, pero la regla se protege igual: la misma persona no firma dos veces.
        var d = Registrar(r.InspectorSoldadura);
        var mismo = r.RecuperadorSoldadura with { Rol = Rol.Recuperador };
        r.Carro.Escanear(mismo, r.Avanzar());
        r.Carro.RecuperarDefecto(d.Id, mismo, r.Avanzar());

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.ValidarDefecto(d.Id, mismo with { Rol = Rol.Inspector }, r.Avanzar()));
    }

    [Fact]
    public void Un_NOK_del_inspector_devuelve_el_defecto_al_recuperador_y_borra_su_sello()
    {
        var d = Recuperado();

        r.Carro.RechazarDefecto(d.Id, r.InspectorSoldadura, "quedó proyección", r.Avanzar());

        Assert.Equal(EstadoDefecto.Pendiente, d.Estado);
        Assert.Null(d.SelloRecuperacion);
    }

    [Fact]
    public void El_recuperador_puede_deshacer_su_sello_antes_de_60_segundos()
    {
        var d = Recuperado();

        r.Carro.DeshacerRecuperacion(d.Id, r.RecuperadorSoldadura, d.Historial[^1].Hora.AddSeconds(59));

        Assert.Equal(EstadoDefecto.Pendiente, d.Estado);
        Assert.Null(d.SelloRecuperacion);
    }

    [Fact]
    public void Despues_de_60_segundos_ya_no_se_puede_deshacer()
    {
        var d = Recuperado();

        Assert.Throws<ReglaDeNegocioException>(() =>
            r.Carro.DeshacerRecuperacion(d.Id, r.RecuperadorSoldadura, d.Historial[^1].Hora.AddSeconds(61)));
    }

    [Fact]
    public void Otro_recuperador_no_deshace_un_sello_ajeno()
    {
        var d = Recuperado();
        var otro = Recuperador("B. Otro", "BO");

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.DeshacerRecuperacion(d.Id, otro, d.Historial[^1].Hora.AddSeconds(5)));
    }

    [Fact]
    public void Solo_un_recuperador_puede_recuperar()
    {
        var d = Registrar(r.InspectorSoldadura);
        r.Carro.Escanear(r.InspectorSoldadura, r.Avanzar());

        var error = Assert.Throws<ReglaDeNegocioException>(() => r.Carro.RecuperarDefecto(d.Id, r.InspectorSoldadura, r.Avanzar()));

        Assert.Contains("recuperador", error.Message);
    }

    [Fact]
    public void Solo_un_inspector_puede_validar()
    {
        var d = Recuperado();

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.ValidarDefecto(d.Id, Recuperador("B. Otro", "BO"), r.Avanzar()));
        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.ValidarDefecto(d.Id, Operario(), r.Avanzar()));
    }

    [Fact]
    public void No_se_valida_un_defecto_que_no_se_ha_recuperado()
    {
        var d = Registrar(r.InspectorSoldadura);

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.ValidarDefecto(d.Id, r.InspectorSoldadura, r.Avanzar()));
    }

    [Fact]
    public void Un_reporte_sin_confirmar_no_se_puede_recuperar()
    {
        var d = Registrar(Operario());
        r.Carro.Escanear(r.RecuperadorSoldadura, r.Avanzar());

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.RecuperarDefecto(d.Id, r.RecuperadorSoldadura, r.Avanzar()));
    }

    [Fact]
    public void El_supervisor_anula_con_motivo_pero_no_un_defecto_validado()
    {
        var abierto = Registrar(r.InspectorSoldadura);
        r.Carro.AnularDefecto(abierto.Id, Supervisor(), MotivoAnulacion.Duplicado, r.Avanzar());
        Assert.Equal(EstadoDefecto.Anulado, abierto.Estado);

        var cerrado = r.DefectoCerradoEnSoldadura();
        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.AnularDefecto(cerrado.Id, Supervisor(), MotivoAnulacion.Duplicado, r.Avanzar()));
    }

    [Fact]
    public void Si_otro_ya_cambio_el_defecto_el_mensaje_dice_en_que_quedo_y_quien()
    {
        var d = Registrar(r.InspectorSoldadura);
        r.Carro.AnularDefecto(d.Id, Supervisor(), MotivoAnulacion.Duplicado, r.Avanzar());
        r.Carro.Escanear(r.RecuperadorSoldadura, r.Avanzar());

        var error = Assert.Throws<ReglaDeNegocioException>(() => r.Carro.RecuperarDefecto(d.Id, r.RecuperadorSoldadura, r.Avanzar()));
        Assert.Equal("Solo se recupera un defecto pendiente. Este fue anulado (Supervisión).", error.Message);
    }

    [Fact]
    public void Solo_el_supervisor_anula()
    {
        var d = Registrar(r.InspectorSoldadura);

        Assert.Throws<ReglaDeNegocioException>(() => r.Carro.AnularDefecto(d.Id, r.InspectorSoldadura, MotivoAnulacion.Duplicado, r.Avanzar()));
    }

    [Fact]
    public void El_supervisor_reabre_un_validado_y_se_borran_los_dos_sellos()
    {
        var d = r.DefectoCerradoEnSoldadura();

        r.Carro.ReabrirDefecto(d.Id, Supervisor(), "reclamo de MADC", r.Avanzar());

        Assert.Equal(EstadoDefecto.Pendiente, d.Estado);
        Assert.Null(d.SelloRecuperacion);
        Assert.Null(d.SelloValidacion);
        Assert.Equal(AccionDefecto.Reabierto, d.Historial[^1].Accion);
    }

    [Fact]
    public void El_historial_guarda_quien_hizo_cada_paso_y_a_que_hora()
    {
        var d = Registrar(r.InspectorSoldadura);
        var t0 = d.Historial[0].Hora;
        r.Carro.Escanear(r.RecuperadorSoldadura, r.Avanzar());
        var t1 = r.Avanzar();
        r.Carro.RecuperarDefecto(d.Id, r.RecuperadorSoldadura, t1);
        var t2 = r.Avanzar();
        r.Carro.ValidarDefecto(d.Id, r.InspectorSoldadura, t2);

        Assert.Equal(
            [
                (AccionDefecto.Registrado, r.InspectorSoldadura.Id, t0),
                (AccionDefecto.Recuperado, r.RecuperadorSoldadura.Id, t1),
                (AccionDefecto.Validado, r.InspectorSoldadura.Id, t2),
            ],
            d.Historial.Select(m => (m.Accion, m.UsuarioId, m.Hora)).ToList());
    }

    [Fact]
    public void El_reporte_del_operario_queda_con_su_puesto_y_el_inspector_puede_indicar_donde_nace()
    {
        var reporte = Registrar(Operario());
        var registrado = r.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Techo, "pestaña deformada", r.InspectorSoldadura, r.Avanzar(), puestoOrigen: "puesto 5");
        var sinPuesto = Registrar(r.InspectorSoldadura);

        Assert.Equal("puesto 3", reporte.PuestoOrigen);
        Assert.Equal("puesto 5", registrado.PuestoOrigen);
        Assert.Null(sinPuesto.PuestoOrigen);
    }

    [Fact]
    public void En_ensamble_el_defecto_va_por_sistema_y_no_por_pieza()
    {
        var e = new Recorrido().EnEnsamble();

        Assert.Throws<ReglaDeNegocioException>(() =>
            e.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Ensamble, LateralDerecho, "mal montado", e.InspectorEnsamble, e.Avanzar()));
        var d = e.Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Ensamble, Ubicacion.EnSistema("cableados"), "mal montado", e.InspectorEnsamble, e.Avanzar());
        Assert.Equal("cableados", d.Ubicacion.Sistema);
    }
}
