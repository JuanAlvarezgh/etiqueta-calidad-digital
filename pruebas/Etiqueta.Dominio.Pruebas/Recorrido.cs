using Etiqueta.Dominio;
using static Etiqueta.Dominio.Pruebas.Personas;

namespace Etiqueta.Dominio.Pruebas;

// Lleva un carro por el recorrido real, paso a paso, hasta la ubicación que pida la prueba.
// Así las pruebas no fabrican estados que la línea no podría producir.
internal sealed class Recorrido
{
    public static readonly Ubicacion LateralDerecho = Ubicacion.EnPieza("LDER", "2B");
    public static readonly Ubicacion Techo = Ubicacion.EnPieza("SUP", "2C");

    public Usuario InspectorSoldadura { get; } = Inspector();
    public Usuario RecuperadorSoldadura { get; } = Recuperador();
    public Usuario InspectorPintura { get; } = Inspector("E. Torres", "ET", BaseLinea.Pintura);
    public Usuario RecuperadorPintura { get; } = Recuperador("C. Güiza", "CG", BaseLinea.Pintura, "R-P1");
    public Usuario InspectorEnsamble { get; } = Inspector("L. Muñoz", "LM", BaseLinea.Ensamble);
    public Usuario RecuperadorEnsamble { get; } = Recuperador("A. Peña", "AP", BaseLinea.Ensamble, "R-E3");
    public Usuario Control { get; } = ControlFinal();
    public Usuario InspectorMadc { get; } = Personas.InspectorMadc();
    public Usuario RecuperadorMadc { get; } = Personas.RecuperadorMadc();
    public Usuario Pagador { get; } = PagadorFinal();

    public DateTimeOffset Hora { get; private set; } = Lunes;
    public Carro Carro { get; } = new("58214", "9FBXK4472", "Sandero", "Gris Estrella", 58214, "4471903", DateOnly.FromDateTime(Lunes.Date));

    public DateTimeOffset Avanzar(int minutos = 1) => Hora = Hora.AddMinutes(minutos);

    public Recorrido EnSoldadura()
    {
        Carro.AsignarTarjeta("T-0458", Preparador(), Avanzar());
        Carro.Escanear(InspectorSoldadura, Avanzar());
        return this;
    }

    public Recorrido EnStockPintura()
    {
        EnSoldadura();
        Carro.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, InspectorSoldadura, Avanzar());
        return this;
    }

    public Recorrido EnPintura()
    {
        EnStockPintura();
        Carro.ConfirmarChasis(InspectorPintura, coincide: true, Avanzar());
        return this;
    }

    public Recorrido EnEnsamble()
    {
        EnPintura();
        Carro.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, InspectorPintura, Avanzar());
        return this;
    }

    public Recorrido EnControles()
    {
        EnEnsamble();
        Carro.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-99813", Control, Avanzar());
        Carro.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A;4F2A", Control, Avanzar());
        Carro.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, InspectorEnsamble, Avanzar());
        return this;
    }

    // Pasa todos los controles finales en serie. Si se indica uno, ese sale NOK con la anomalía.
    public Recorrido EnMadc(Recuadro? nok = null, string anomalia = "ruido")
    {
        EnControles();
        foreach (var r in Recuadros.ControlesFinales)
            Carro.DarVoBo(r, r == nok ? Resultado.Nok : Resultado.Ok, r == nok ? anomalia : null, null, Control, Avanzar());
        return this;
    }

    public Recorrido ConVoBoMadc()
    {
        EnMadc();
        Carro.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, InspectorMadc, Avanzar());
        return this;
    }

    // Defecto que registra el inspector de soldadura, recuperado y validado.
    public Defecto DefectoCerradoEnSoldadura()
    {
        var d = Carro.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, LateralDerecho, "proyección de soldadura", InspectorSoldadura, Avanzar());
        Carro.Escanear(RecuperadorSoldadura, Avanzar());
        Carro.RecuperarDefecto(d.Id, RecuperadorSoldadura, Avanzar());
        Carro.ValidarDefecto(d.Id, InspectorSoldadura, Avanzar());
        return d;
    }
}
