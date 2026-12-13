namespace Etiqueta.Dominio;

// Un defecto se cierra como en la hoja: el recuperador pone su sello redondo (iniciales del puesto)
// y el inspector lo valida con su sello cuadrado «OK + iniciales». Se modifica solo a través del carro,
// que conoce dónde está y quién lo escaneó.
public sealed class Defecto
{
    private readonly List<Movimiento> historial = [];

    public Guid Id { get; private set; }
    public BaseLinea Base { get; private set; }
    public Ubicacion Ubicacion { get; private set; } = null!;
    public string Problema { get; private set; } = "";
    // Dónde nace el defecto (el puesto de soldadura, la cabina de pintura): de ahí sale el «revisar el puesto 3».
    public string? PuestoOrigen { get; private set; }
    // Lo que la persona quiso agregar con sus palabras («rayón de 3 cm cerca de la manija»). Es opcional.
    public string? Descripcion { get; private set; }
    public const int LargoDescripcion = 300;
    public const int LargoProblema = 200;
    public const int LargoPuestoOrigen = 40;
    public EstadoDefecto Estado { get; private set; }
    public string? SelloRecuperacion { get; private set; }
    public Guid? RecuperadoPor { get; private set; }
    public DateTimeOffset? HoraRecuperacion { get; private set; }
    public string? SelloValidacion { get; private set; }
    public Guid? ValidadoPor { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public IReadOnlyList<Movimiento> Historial => historial;

    public bool EstaAbierto => Estado is EstadoDefecto.Reportado or EstadoDefecto.Pendiente or EstadoDefecto.Recuperado;

    private Defecto() { }

    internal static Defecto Registrar(Guid id, BaseLinea base_, Ubicacion ubicacion, string problema, Usuario quien, DateTimeOffset hora,
        string? puestoOrigen = null, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(problema)) throw new ReglaDeNegocioException("defecto.elijaProblema", "Elija el problema.");
        descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (descripcion?.Length > LargoDescripcion)
            throw new ReglaDeNegocioException("defecto.descripcionLarga", $"La descripción pasa de {LargoDescripcion} caracteres.", new { maximo = LargoDescripcion });
        var estado = quien.Rol switch
        {
            Rol.Operario => EstadoDefecto.Reportado,
            Rol.Inspector or Rol.ControlFinal => EstadoDefecto.Pendiente,
            _ => throw new ReglaDeNegocioException("defecto.soloInspectorUOperario", "Solo el inspector o el operario registran defectos."),
        };
        var defecto = new Defecto
        {
            Id = id, Base = base_, Ubicacion = ubicacion, Problema = problema.Trim(), Estado = estado, CreadoEn = hora, Descripcion = descripcion,
            // El operario reporta lo que ve en su propio puesto; el inspector lo indica si lo sabe.
            PuestoOrigen = quien.Rol == Rol.Operario ? quien.Puesto : string.IsNullOrWhiteSpace(puestoOrigen) ? null : puestoOrigen.Trim(),
        };
        defecto.Anotar(AccionDefecto.Registrado, quien, null, hora);
        return defecto;
    }

    internal void Confirmar(Usuario inspector, DateTimeOffset hora)
    {
        ExigirRol(inspector, Rol.Inspector, "defecto.soloInspectorConfirma", "Solo el inspector confirma un reporte.");
        ExigirEstado(EstadoDefecto.Reportado, "defecto.soloConfirmaReportado", "Solo se confirma un reporte que está por confirmar.");
        Estado = EstadoDefecto.Pendiente;
        Anotar(AccionDefecto.Confirmado, inspector, null, hora);
    }

    internal void Descartar(Usuario inspector, string motivo, DateTimeOffset hora)
    {
        ExigirRol(inspector, Rol.Inspector, "defecto.soloInspectorDescarta", "Solo el inspector descarta un reporte.");
        ExigirEstado(EstadoDefecto.Reportado, "defecto.soloDescartaReportado", "Solo se descarta un reporte que está por confirmar.");
        ExigirMotivo(motivo);
        Estado = EstadoDefecto.Anulado;
        Anotar(AccionDefecto.Descartado, inspector, null, hora, motivo);
    }

    internal void Recuperar(Usuario recuperador, DateTimeOffset hora)
    {
        ExigirRol(recuperador, Rol.Recuperador, "defecto.soloRecuperador", "Solo un recuperador puede recuperar el defecto.");
        ExigirEstado(EstadoDefecto.Pendiente, "defecto.soloRecuperaPendiente", "Solo se recupera un defecto pendiente.");
        Estado = EstadoDefecto.Recuperado;
        SelloRecuperacion = recuperador.Puesto ?? recuperador.Iniciales;
        RecuperadoPor = recuperador.Id;
        HoraRecuperacion = hora;
        Anotar(AccionDefecto.Recuperado, recuperador, SelloRecuperacion, hora);
    }

    internal void Deshacer(Usuario recuperador, DateTimeOffset hora)
    {
        ExigirEstado(EstadoDefecto.Recuperado, "defecto.soloDeshaceRecuperado", "Solo se deshace un sello de recuperación.");
        if (RecuperadoPor != recuperador.Id) throw new ReglaDeNegocioException("defecto.soloQuienSello", "Solo quien puso el sello puede deshacerlo.");
        if (hora - HoraRecuperacion > Reglas.VentanaDeshacer)
            throw new ReglaDeNegocioException("defecto.pasoElMinuto", "Pasó el minuto para deshacer. Pida al inspector un NOK.");
        QuitarSelloRecuperacion();
        Estado = EstadoDefecto.Pendiente;
        Anotar(AccionDefecto.Deshecho, recuperador, null, hora);
    }

    internal void Validar(Usuario inspector, DateTimeOffset hora)
    {
        ExigirRol(inspector, Rol.Inspector, "defecto.soloInspectorValida", "Solo un inspector puede validar la recuperación.");
        ExigirEstado(EstadoDefecto.Recuperado, "defecto.soloValidaRecuperado", "Solo se valida un defecto recuperado.");
        if (inspector.Id == RecuperadoPor) throw new ReglaDeNegocioException("defecto.noValidaPropia", "Quien recupera no puede validar su propia recuperación.");
        Estado = EstadoDefecto.Validado;
        SelloValidacion = $"OK {inspector.Iniciales}";
        ValidadoPor = inspector.Id;
        Anotar(AccionDefecto.Validado, inspector, SelloValidacion, hora);
    }

    internal void Rechazar(Usuario inspector, string? motivo, DateTimeOffset hora)
    {
        ExigirRol(inspector, Rol.Inspector, "defecto.soloInspectorRechaza", "Solo un inspector puede rechazar la recuperación.");
        ExigirEstado(EstadoDefecto.Recuperado, "defecto.soloRechazaRecuperado", "Solo se rechaza un defecto recuperado.");
        QuitarSelloRecuperacion();
        Estado = EstadoDefecto.Pendiente;
        Anotar(AccionDefecto.Rechazado, inspector, null, hora, motivo);
    }

    internal void Anular(Usuario supervisor, MotivoAnulacion motivo, DateTimeOffset hora)
    {
        ExigirRol(supervisor, Rol.Supervisor, "defecto.soloSupervisorAnula", "Solo el supervisor anula un defecto.");
        if (Estado is EstadoDefecto.Validado) throw new ReglaDeNegocioException("defecto.validadoNoSeAnula", "Un defecto validado no se anula: se reabre.");
        if (Estado is EstadoDefecto.Anulado) throw new ReglaDeNegocioException("defecto.yaAnulado", "El defecto ya está anulado.");
        Estado = EstadoDefecto.Anulado;
        Anotar(AccionDefecto.Anulado, supervisor, null, hora, motivo.ToString());
    }

    internal void Reabrir(Usuario supervisor, string motivo, DateTimeOffset hora)
    {
        ExigirRol(supervisor, Rol.Supervisor, "defecto.soloSupervisorReabre", "Solo el supervisor reabre un defecto.");
        ExigirEstado(EstadoDefecto.Validado, "defecto.soloReabreValidado", "Solo se reabre un defecto validado.");
        ExigirMotivo(motivo);
        QuitarSelloRecuperacion();
        SelloValidacion = null;
        ValidadoPor = null;
        Estado = EstadoDefecto.Pendiente;
        Anotar(AccionDefecto.Reabierto, supervisor, null, hora, motivo);
    }

    private void QuitarSelloRecuperacion()
    {
        SelloRecuperacion = null;
        RecuperadoPor = null;
        HoraRecuperacion = null;
    }

    private static void ExigirRol(Usuario quien, Rol rol, string codigo, string texto)
    {
        if (quien.Rol != rol) throw new ReglaDeNegocioException(codigo, texto);
    }

    // Lo que llega tarde desde un celular sin red puede encontrar el defecto ya cambiado por otra persona:
    // el mensaje dice en qué quedó y quién lo dejó así, para entenderlo sin ir a buscar.
    private void ExigirEstado(EstadoDefecto estado, string codigo, string texto)
    {
        if (Estado == estado) return;
        var ultimo = historial[^1]; // todo defecto nace con su registro en el historial
        var (como, frase) = Estado switch
        {
            EstadoDefecto.Reportado => ("Reportado", "está por confirmar"),
            EstadoDefecto.Pendiente => ("Pendiente", "está pendiente de recuperar"),
            EstadoDefecto.Recuperado => ("Recuperado", "ya tiene sello de recuperación"),
            EstadoDefecto.Validado => ("Validado", "ya está validado"),
            _ when ultimo.Accion == AccionDefecto.Descartado => ("Descartado", "fue descartado"),
            _ => ("Anulado", "fue anulado"),
        };
        throw new ReglaDeNegocioException(codigo, $"{texto} Este {frase} ({ultimo.NombreUsuario}).", new { como, quien = ultimo.NombreUsuario });
    }

    private static void ExigirMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ReglaDeNegocioException("comun.indiqueMotivo", "Indique el motivo.");
    }

    private void Anotar(AccionDefecto accion, Usuario quien, string? sello, DateTimeOffset hora, string? detalle = null)
        => historial.Add(new Movimiento(accion, quien.Id, quien.Nombre, sello, hora, detalle));
}
