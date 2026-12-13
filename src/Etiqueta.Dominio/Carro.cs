namespace Etiqueta.Dominio;

// El carro es la raíz: todo lo que antes se escribía o se sellaba en la hoja pasa por aquí.
// La tarjeta solo lo identifica; el historial completo vive en el carro y queda en su VIN.
public sealed class Carro
{
    private readonly List<Defecto> defectos = [];
    private readonly List<VoBo> voBos = [];
    private readonly List<Escaneo> escaneos = [];
    private readonly List<RegistroFicha> ficha = [];

    public string Cabina { get; private set; } = "";
    public string Vin { get; private set; } = "";
    public string Modelo { get; private set; } = "";
    public string Color { get; private set; } = "";
    public int Secuencia { get; private set; }
    public string OrdenFabricacion { get; private set; } = "";
    public DateOnly FechaAlta { get; private set; }
    public string? Motor { get; private set; }
    // Del secuencial: qué día y turno se hace, en qué lote va (posición «2 de 4»), a qué país y qué versión.
    public DateOnly? FechaProgramada { get; private set; }
    public string? TurnoProgramado { get; private set; }
    public string? Prefijo { get; private set; }
    public string? Lote { get; private set; }
    public int? PosicionLote { get; private set; }
    public int? CantidadLote { get; private set; }
    public string? Destino { get; private set; }
    public string? VersionComercial { get; private set; }
    public string? TarjetaActual { get; private set; }
    public UbicacionCarro Ubicacion { get; private set; }
    public bool ChasisConfirmado { get; private set; }
    public Certificacion? Certificacion { get; private set; }
    // SHA-256 de la hoja al certificar. Ver HuellaDeHoja.
    public string? Huella { get; private set; }
    public uint Version { get; private set; }

    public IReadOnlyList<Defecto> Defectos => defectos;
    public IReadOnlyList<VoBo> VoBos => voBos;
    public IReadOnlyList<Escaneo> Escaneos => escaneos;
    public IReadOnlyList<RegistroFicha> Ficha => ficha;

    public BaseLinea? BaseActual => Ubicaciones.BaseDe(Ubicacion);

    private Carro() { }

    public Carro(string cabina, string vin, string modelo, string color, int secuencia, string ordenFabricacion, DateOnly fechaAlta)
    {
        Cabina = cabina;
        Vin = vin;
        Modelo = modelo;
        Color = color;
        Secuencia = secuencia;
        OrdenFabricacion = ordenFabricacion;
        FechaAlta = fechaAlta;
        Ubicacion = UbicacionCarro.BaseRodante;
    }

    // El carro sale de una fila del secuencial; «posición» es su lugar dentro del lote (1 a la cantidad).
    public void Programar(LoteSecuencial lote, int posicion)
    {
        if (posicion < 1 || posicion > lote.Cantidad)
            throw new ReglaDeNegocioException("secuencial.posicion", $"La posición {posicion} no cabe en un lote de {lote.Cantidad}.", new { posicion, cantidad = lote.Cantidad });
        FechaProgramada = lote.Fecha;
        TurnoProgramado = lote.Turno;
        Prefijo = lote.Prefijo;
        Lote = lote.Numero;
        PosicionLote = posicion;
        CantidadLote = lote.Cantidad;
        Destino = lote.Destino;
        VersionComercial = lote.Version;
    }

    public int DiasEnPlanta(DateOnly hoy) => hoy.DayNumber - FechaAlta.DayNumber;

    // La hoja certificada no cambió desde la firma: su huella de hoy es la misma que la de ese momento.
    public bool HojaIntegra() => Huella is not null && HuellaDeHoja.Calcular(this) == Huella;

    public VoBo? VoBoDe(Recuadro r) => voBos.FirstOrDefault(v => v.Recuadro == r);

    public IReadOnlyList<Recuadro> RecuadrosSinOk() =>
        Recuadros.Orden.Where(r => VoBoDe(r)?.Resultado != Resultado.Ok).ToList();

    public IEnumerable<Defecto> Abiertos(BaseLinea? base_ = null) =>
        defectos.Where(d => d.EstaAbierto && (base_ is null || d.Base == base_));

    // ---------------------------------------------------------------- Tarjeta y recorrido

    // Base rodante: la tarjeta se cuelga donde hoy va la hoja y toma el carro que toca en el secuencial.
    // La identificación SANOP sale de la secuencia.
    public void AsignarTarjeta(string tarjeta, Usuario quien, DateTimeOffset hora)
    {
        ExigirRol(quien, "carro.soloPreparadorAsigna", "Solo el preparador o el supervisor asignan tarjetas.", Rol.Preparador, Rol.Supervisor);
        ExigirNoCertificado();
        if (TarjetaActual is not null) throw new ReglaDeNegocioException("carro.yaTieneTarjeta", $"La cabina {Cabina} ya tiene la tarjeta {TarjetaActual}.", new { cabina = Cabina, tarjeta = TarjetaActual });
        TarjetaActual = tarjeta;
        PonerVoBo(new VoBo(Recuadro.Sanop, Resultado.Ok, null, $"secuencia {Secuencia}", quien.Id, quien.Nombre, hora));
    }

    public void ReemplazarTarjeta(string nueva, Usuario supervisor, DateTimeOffset hora)
    {
        ExigirRol(supervisor, "carro.soloSupervisorReemplaza", "Solo el supervisor reemplaza una tarjeta.", Rol.Supervisor);
        ExigirNoCertificado();
        TarjetaActual = nueva;
    }

    // Cada lectura de la tarjeta deja constancia de quién la leyó y cuándo. Si la persona es de una base
    // más adelante en la línea, el carro ya está allí: la línea nunca espera al sistema.
    // A Pintura no se entra escaneando: hay que confirmar el chasís, porque la tarjeta vuelve del stock.
    // Los puestos de control no mueven el carro: motor y llaves se leen todavía en Ensamble,
    // y a MADC se pasa cuando están todos los controles en serie.
    public void Escanear(Usuario quien, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        escaneos.Add(new Escaneo(quien.Id, hora));
        if (TarjetaActual is null || quien.Rol is Rol.Preparador or Rol.Supervisor or Rol.ControlFinal) return;
        UbicacionCarro? destino = quien.Base switch
        {
            BaseLinea.Soldadura => UbicacionCarro.Soldadura,
            BaseLinea.Ensamble => UbicacionCarro.Ensamble,
            BaseLinea.Madc => UbicacionCarro.Madc,
            _ => null,
        };
        if (destino > Ubicacion) Ubicacion = destino.Value;
    }

    public bool ConfirmarChasis(Usuario inspector, bool coincide, DateTimeOffset hora)
    {
        ExigirInspectorDe(inspector, BaseLinea.Pintura, Mensaje.De("carro.soloInspectorPinturaChasis", "Solo el inspector de pintura confirma el chasís."));
        ExigirNoCertificado();
        escaneos.Add(new Escaneo(inspector.Id, hora));
        if (!coincide) return false;
        ChasisConfirmado = true;
        if (Ubicacion < UbicacionCarro.Pintura) Ubicacion = UbicacionCarro.Pintura;
        return true;
    }

    // ---------------------------------------------------------------- Defectos

    public Defecto RegistrarDefecto(Guid id, BaseLinea base_, Ubicacion ubicacion, string problema, Usuario quien, DateTimeOffset hora,
        string? puestoOrigen = null, string? descripcion = null)
    {
        ExigirNoCertificado();
        if (quien.Base != base_) throw new ReglaDeNegocioException("carro.defectoDeOtraBase", "Solo se registran defectos de su propia base.");
        ExigirUbicacionValida(base_, ubicacion);
        if (base_ == BaseLinea.Pintura && !ChasisConfirmado) throw new ReglaDeNegocioException(ConfirmeChasis);
        if (defectos.Any(d => d.Id == id)) throw new ReglaDeNegocioException("carro.registroExiste", "Ese registro ya existe.");
        var defecto = Defecto.Registrar(id, base_, ubicacion, problema, quien, hora, puestoOrigen, descripcion);
        defectos.Add(defecto);
        // Un defecto de una base que ya dio su Vo. Bo. (p. ej. registrado sin red y enviado después) deja ese Vo. Bo.
        // sin efecto: ningún carro avanza con defectos abiertos. Se vuelve a dar cuando el defecto quede validado.
        if (Recuadros.DeBase(base_) is { } recuadro && VoBoDe(recuadro) is { Resultado: Resultado.Ok })
            voBos.RemoveAll(v => v.Recuadro == recuadro);
        return defecto;
    }

    public void ConfirmarReporte(Guid defectoId, Usuario inspector, DateTimeOffset hora)
    {
        var d = Buscar(defectoId);
        if (inspector.Base != d.Base) throw new ReglaDeNegocioException("carro.confirmaInspectorDeLaBase", "Confirma el inspector de la base del reporte.");
        d.Confirmar(inspector, hora);
    }

    public void DescartarReporte(Guid defectoId, Usuario inspector, string motivo, DateTimeOffset hora)
    {
        var d = Buscar(defectoId);
        if (inspector.Base != d.Base) throw new ReglaDeNegocioException("carro.descartaInspectorDeLaBase", "Descarta el inspector de la base del reporte.");
        d.Descartar(inspector, motivo, hora);
    }

    // El recuperador sella los pendientes de cualquier base de un carro que está en su base,
    // siempre que lo haya escaneado hace poco: así no se cierran defectos en lote al final del turno.
    public void RecuperarDefecto(Guid defectoId, Usuario recuperador, DateTimeOffset hora, TimeSpan? ventana = null)
    {
        ExigirNoCertificado();
        var d = Buscar(defectoId);
        if (recuperador.Rol != Rol.Recuperador) throw new ReglaDeNegocioException("defecto.soloRecuperador", "Solo un recuperador puede recuperar el defecto.");
        if (recuperador.Base != BaseActual) throw new ReglaDeNegocioException("carro.noEstaEnSuBase", "El carro no está en su base.");
        var limite = ventana ?? Reglas.VentanaDeEscaneo;
        if (!escaneos.Any(e => e.UsuarioId == recuperador.Id && e.Hora <= hora && hora - e.Hora <= limite))
            throw new ReglaDeNegocioException("carro.escaneeAntesDeSellar", "Escanee la tarjeta del carro antes de poner su sello.");
        d.Recuperar(recuperador, hora);
    }

    public void DeshacerRecuperacion(Guid defectoId, Usuario recuperador, DateTimeOffset hora) =>
        Buscar(defectoId).Deshacer(recuperador, hora);

    // Valida el inspector de la base donde está el carro.
    public void ValidarDefecto(Guid defectoId, Usuario inspector, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        var d = Buscar(defectoId);
        ExigirInspectorDeAqui(inspector);
        d.Validar(inspector, hora);
    }

    public void RechazarDefecto(Guid defectoId, Usuario inspector, string? motivo, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        var d = Buscar(defectoId);
        ExigirInspectorDeAqui(inspector);
        d.Rechazar(inspector, motivo, hora);
    }

    public void AnularDefecto(Guid defectoId, Usuario supervisor, MotivoAnulacion motivo, DateTimeOffset hora) =>
        Buscar(defectoId).Anular(supervisor, motivo, hora);

    public void ReabrirDefecto(Guid defectoId, Usuario supervisor, string motivo, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        Buscar(defectoId).Reabrir(supervisor, motivo, hora);
    }

    // ---------------------------------------------------------------- Vo. Bo.

    private static readonly Mensaje ConfirmeChasis = Mensaje.De("carro.confirmeChasis", "Confirme primero el chasís: la tarjeta volvió del stock.");

    public (bool Puede, Mensaje? Motivo) PuedeDarVoBo(Recuadro recuadro)
    {
        if (Certificacion is not null) return (false, Mensaje.De("carro.yaCertificado", "El carro ya está certificado."));
        if (Recuadros.BaseDe(recuadro) is { } base_)
        {
            if (base_ == BaseLinea.Pintura && !ChasisConfirmado) return (false, ConfirmeChasis);
            var n = Abiertos(base_).Count();
            return n > 0
                ? (false, Mensaje.De("carro.voboConAbiertos", $"No se puede dar el Vo. Bo.: quedan {n} defectos sin recuperar o sin validar.", new { cantidad = n }))
                : (true, null);
        }
        if (recuadro == Recuadro.Madc)
        {
            var n = Abiertos().Count();
            return n > 0
                ? (false, Mensaje.De("carro.voboMadcConAbiertos", $"No se puede dar el Vo. Bo. de MADC: quedan {n} defectos abiertos.", new { cantidad = n }))
                : (true, null);
        }
        return (true, null);
    }

    public void DarVoBo(Recuadro recuadro, Resultado resultado, string? detalle, string? datos, Usuario quien, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        switch (recuadro)
        {
            case Recuadro.Sanop:
                throw new ReglaDeNegocioException("carro.sanopAutomatico", "La identificación SANOP se marca sola al asignar la tarjeta.");

            case Recuadro.Soldadura or Recuadro.Pintura or Recuadro.Ensamble:
                var base_ = Recuadros.BaseDe(recuadro)!.Value;
                ExigirInspectorDe(quien, base_, Mensaje.De("carro.soloInspectorDaVoBo", $"Solo el inspector de {Recuadros.Nombre(recuadro)} da este Vo. Bo.", new { recuadro }));
                if (resultado != Resultado.Ok) throw new ReglaDeNegocioException("carro.voboBaseSoloOk", "El Vo. Bo. de la base solo se da en OK.");
                ExigirPuede(recuadro);
                PonerVoBo(new VoBo(recuadro, resultado, null, datos, quien.Id, quien.Nombre, hora));
                Avanzar(recuadro switch
                {
                    Recuadro.Soldadura => UbicacionCarro.StockPintura,
                    Recuadro.Pintura => UbicacionCarro.Ensamble,
                    _ => UbicacionCarro.Controles,
                });
                break;

            case Recuadro.Madc:
                ExigirInspectorDe(quien, BaseLinea.Madc, Mensaje.De("carro.soloInspectorMadc", "Solo el inspector MADC da el Vo. Bo. de MADC."));
                if (resultado != Resultado.Ok) throw new ReglaDeNegocioException("carro.voboMadcSoloOk", "El Vo. Bo. de MADC solo se da en OK.");
                ExigirPuede(recuadro);
                PonerVoBo(new VoBo(recuadro, resultado, null, datos, quien.Id, quien.Nombre, hora));
                break;

            default:
                // Datos del carro (motor, llaves) y controles finales en serie.
                if (quien.Rol != Rol.ControlFinal) throw new ReglaDeNegocioException("carro.soloControlesFinales", "Solo controles finales registra este recuadro.");
                if (resultado == Resultado.Nok)
                {
                    if (string.IsNullOrWhiteSpace(detalle)) throw new ReglaDeNegocioException("carro.indiqueAnomalia", "Indique la anomalía del NOK.");
                    var pendiente = Defecto.Registrar(Guid.CreateVersion7(), BaseLinea.Madc,
                        Dominio.Ubicacion.EnSistema(Recuadros.SistemaParaNok(recuadro, detalle)),
                        $"{Recuadros.Nombre(recuadro)}: {detalle}", quien, hora, Recuadros.Nombre(recuadro));
                    defectos.Add(pendiente);
                }
                if (recuadro == Recuadro.Motor && resultado == Resultado.Ok && !string.IsNullOrWhiteSpace(datos)) Motor = datos;
                PonerVoBo(new VoBo(recuadro, resultado, detalle, datos, quien.Id, quien.Nombre, hora));
                if (Recuadros.ControlesFinales.All(r => VoBoDe(r) is not null)) Avanzar(UbicacionCarro.Madc);
                break;
        }
    }

    // ---------------------------------------------------------------- MADC y certificación

    // Ficha de validación de retoques: el recuperador MADC sella un sistema y quedan recuperados
    // todos los pendientes de ese sistema.
    public void RegistrarFicha(string sistema, ChequeoFicha chequeo, IReadOnlyList<string> piezasIntervenidas, Usuario recuperador, DateTimeOffset hora)
    {
        ExigirNoCertificado();
        if (recuperador.Rol != Rol.Recuperador || recuperador.Base != BaseLinea.Madc)
            throw new ReglaDeNegocioException("carro.fichaRecuperadorMadc", "La ficha la llena el recuperador MADC.");
        if (!chequeo.Completo) throw new ReglaDeNegocioException("carro.marqueTresChequeos", "Marque los tres chequeos antes de poner su sello.");
        var pendientes = defectos.Where(d => d.Estado == EstadoDefecto.Pendiente && d.Ubicacion.Sistema == sistema).ToList();
        if (pendientes.Count == 0) throw new ReglaDeNegocioException("carro.sinPendientesEnSistema", $"No hay pendientes en {sistema}.", new { sistema });
        foreach (var d in pendientes) d.Recuperar(recuperador, hora);
        ficha.Add(new RegistroFicha(sistema, [.. piezasIntervenidas], recuperador.Id, recuperador.Puesto ?? recuperador.Iniciales, hora));
    }

    // Firma final del pagador. La contraseña se verifica afuera, en la misma petición. El chequeo que se exige
    // lo define calidad en administración; sin otro dato, el de la hoja. Devuelve la tarjeta que vuelve al buzón.
    public string? Certificar(Usuario pagador, IReadOnlyCollection<string> chequeo, DateTimeOffset hora, IReadOnlyCollection<string>? exigido = null)
    {
        ExigirRol(pagador, "carro.soloPagadorCertifica", "Solo el pagador final certifica.", Rol.PagadorFinal);
        ExigirNoCertificado();
        var abiertos = Abiertos().Count();
        if (abiertos > 0) throw new ReglaDeNegocioException("carro.certificarConPendientes", $"No se puede certificar: quedan {abiertos} pendientes.", new { cantidad = abiertos });
        // Un control en NOK dejó un pendiente en MADC; si ya no queda nada abierto, se recuperó y validó allí.
        // Los Vo. Bo. de base y de MADC solo existen en OK.
        foreach (var r in Recuadros.Orden)
            if (VoBoDe(r) is null) throw new ReglaDeNegocioException("carro.faltaVoBo", $"Falta el Vo. Bo. de {Recuadros.Nombre(r)}.", new { recuadro = r });
        if (!(exigido ?? Reglas.ChequeoAntesDeEntregar).All(chequeo.Contains))
            throw new ReglaDeNegocioException("carro.completeChequeo", "Complete el chequeo antes de entregar.");

        Certificacion = new Certificacion(pagador.Id, pagador.Nombre, hora);
        Ubicacion = UbicacionCarro.Certificado;
        Huella = HuellaDeHoja.Calcular(this);
        var liberada = TarjetaActual;
        TarjetaActual = null;
        return liberada;
    }

    // ---------------------------------------------------------------- Apoyo

    private Defecto Buscar(Guid id) =>
        defectos.FirstOrDefault(d => d.Id == id) ?? throw new ReglaDeNegocioException("carro.defectoDeOtroCarro", "Ese defecto no es de este carro.");

    private void PonerVoBo(VoBo voBo)
    {
        voBos.RemoveAll(v => v.Recuadro == voBo.Recuadro);
        voBos.Add(voBo);
    }

    private void Avanzar(UbicacionCarro destino)
    {
        if (destino > Ubicacion) Ubicacion = destino;
    }

    private void ExigirPuede(Recuadro r)
    {
        var (puede, motivo) = PuedeDarVoBo(r);
        if (!puede) throw new ReglaDeNegocioException(motivo!);
    }

    private void ExigirNoCertificado()
    {
        if (Certificacion is not null) throw new ReglaDeNegocioException("carro.cabinaCertificada", $"La cabina {Cabina} ya está certificada.", new { cabina = Cabina });
    }

    private void ExigirInspectorDeAqui(Usuario inspector)
    {
        if (inspector.Rol == Rol.Inspector && inspector.Base != BaseActual)
            throw new ReglaDeNegocioException("carro.validaInspectorDeAqui", "Valida el inspector de la base donde está el carro.");
    }

    private static void ExigirInspectorDe(Usuario quien, BaseLinea base_, Mensaje mensaje)
    {
        if (quien.Rol != Rol.Inspector || quien.Base != base_) throw new ReglaDeNegocioException(mensaje);
    }

    private static void ExigirRol(Usuario quien, string codigo, string texto, params Rol[] roles)
    {
        if (!roles.Contains(quien.Rol)) throw new ReglaDeNegocioException(codigo, texto);
    }

    private static void ExigirUbicacionValida(BaseLinea base_, Ubicacion u)
    {
        switch (base_)
        {
            case BaseLinea.Soldadura or BaseLinea.Pintura when string.IsNullOrWhiteSpace(u.Pieza):
                throw new ReglaDeNegocioException("carro.toquePieza", "Toque la pieza en el dibujo.");
            case BaseLinea.Ensamble or BaseLinea.Madc when string.IsNullOrWhiteSpace(u.Sistema):
                throw new ReglaDeNegocioException("carro.elijaSistema", "Elija el sistema.");
            case BaseLinea.ControlesFinales:
                throw new ReglaDeNegocioException("carro.controlesRegistranNok", "En controles finales se registra un NOK, no un defecto.");
        }
    }
}
