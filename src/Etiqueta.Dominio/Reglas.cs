namespace Etiqueta.Dominio;

public enum CargaBateria { UnMinuto, TreintaMinutos, OchoHoras, CambioDeBateria }

public static class Reglas
{
    // Regla de la ficha de validación: la carga de la batería según los días que lleva el carro en planta.
    public static CargaBateria Bateria(int diasEnPlanta) => diasEnPlanta switch
    {
        < 7 => CargaBateria.UnMinuto,
        <= 30 => CargaBateria.TreintaMinutos,
        <= 90 => CargaBateria.OchoHoras,
        _ => CargaBateria.CambioDeBateria,
    };

    // Chequeo antes de entregar que firma el pagador final, como viene en la hoja. Calidad lo cambia en administración.
    public static readonly IReadOnlyList<string> ChequeoAntesDeEntregar =
    [
        "batería totalmente cargada y bornes apretados",
        "presencia de las 2 llaves",
        "encendedor, radio y documentos de bordo",
        "aspecto general sin manchas, rayas ni golpes",
    ];

    // Tiempo durante el cual el recuperador puede sellar después de escanear el carro (contra cierres en lote).
    public static readonly TimeSpan VentanaDeEscaneo = TimeSpan.FromMinutes(30);

    // Tiempo para deshacer un sello puesto por error.
    public static readonly TimeSpan VentanaDeshacer = TimeSpan.FromSeconds(60);
}

public static class Recuadros
{
    public static readonly IReadOnlyList<Recuadro> Orden = Enum.GetValues<Recuadro>();

    // Controles finales en serie, en puestos distintos, más los planes de vigilancia.
    public static readonly IReadOnlyList<Recuadro> ControlesFinales =
        [Recuadro.Pev, Recuadro.Alineacion, Recuadro.Rodaje, Recuadro.Pista, Recuadro.Guaje, Recuadro.Pesd, Recuadro.Vigilancia];

    public static BaseLinea? BaseDe(Recuadro r) => r switch
    {
        Recuadro.Soldadura => BaseLinea.Soldadura,
        Recuadro.Pintura => BaseLinea.Pintura,
        Recuadro.Ensamble => BaseLinea.Ensamble,
        _ => null,
    };

    // El recuadro de Vo. Bo. que firma cada base (MADC incluida).
    public static Recuadro? DeBase(BaseLinea b) => b switch
    {
        BaseLinea.Soldadura => Recuadro.Soldadura,
        BaseLinea.Pintura => Recuadro.Pintura,
        BaseLinea.Ensamble => Recuadro.Ensamble,
        BaseLinea.Madc => Recuadro.Madc,
        _ => null,
    };

    public static string Nombre(Recuadro r) => r switch
    {
        Recuadro.Soldadura => "soldadura",
        Recuadro.Pintura => "pintura",
        Recuadro.Ensamble => "ensamble",
        Recuadro.Sanop => "identificación SANOP",
        Recuadro.Motor => "n.º de motor",
        Recuadro.Llaves => "llaves",
        Recuadro.Pev => "PEV",
        Recuadro.Alineacion => "alineación",
        Recuadro.Rodaje => "banco de rodaje",
        Recuadro.Pista => "pista de prueba",
        Recuadro.Guaje => "guaje",
        Recuadro.Pesd => "PESD",
        Recuadro.Vigilancia => "planes de vigilancia",
        Recuadro.Madc => "MADC",
        _ => r.ToString(),
    };

    // Sistema de la ficha MADC al que va el pendiente que crea un NOK de control.
    public static string SistemaParaNok(Recuadro r, string anomalia) => (r, anomalia) switch
    {
        (Recuadro.Pev, _) => "eléctricos",
        (Recuadro.Alineacion, _) => "trenes delantero y trasero",
        (Recuadro.Rodaje, "ABS" or "frenado delantero" or "frenado trasero") => "frenos",
        (Recuadro.Rodaje, "velocímetro") => "tablero de bordo",
        (Recuadro.Pista, "ruido" or "vibración") => "ruidos",
        (Recuadro.Pista, "dirección") => "volante",
        (Recuadro.Pista, "frenos") => "frenos",
        (Recuadro.Guaje, "fuga de líquido") => "motor y caja",
        (Recuadro.Guaje, "cableado o tubería suelta") => "cableados",
        _ => "otros",
    };
}

public static class Ubicaciones
{
    public static BaseLinea? BaseDe(UbicacionCarro u) => u switch
    {
        UbicacionCarro.Soldadura => BaseLinea.Soldadura,
        UbicacionCarro.StockPintura or UbicacionCarro.Pintura => BaseLinea.Pintura,
        UbicacionCarro.Ensamble => BaseLinea.Ensamble,
        UbicacionCarro.Controles => BaseLinea.ControlesFinales,
        UbicacionCarro.Madc => BaseLinea.Madc,
        _ => null,
    };
}
