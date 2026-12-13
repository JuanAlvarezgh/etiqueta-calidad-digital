namespace Etiqueta.Dominio;

public enum EstadoLlamado { Abierto, Atendido }

// «Llamar al supervisor» es un botón de la app, no un botón físico. Un reporte del operario
// también abre un llamado al inspector de su base.
public sealed class Llamado
{
    private static readonly Rol[] PuedenLlamar = [Rol.Operario, Rol.Inspector, Rol.Recuperador, Rol.ControlFinal];

    public Guid Id { get; private set; }
    public BaseLinea Base { get; private set; }
    public string Puesto { get; private set; } = "";
    public string? Cabina { get; private set; }
    public string Texto { get; private set; } = "";
    public EstadoLlamado Estado { get; private set; }
    public Guid CreadoPor { get; private set; }
    public string NombreCreador { get; private set; } = "";
    public DateTimeOffset Hora { get; private set; }
    public Guid? AtendidoPor { get; private set; }
    public string? NombreAtendio { get; private set; }
    public DateTimeOffset? HoraAtencion { get; private set; }
    public uint Version { get; private set; }

    public int? MinutosDeEspera => HoraAtencion is { } h ? (int)(h - Hora).TotalMinutes : null;

    private Llamado() { }

    public static Llamado Crear(Guid id, Usuario quien, string? cabina, string texto, DateTimeOffset hora)
    {
        if (!PuedenLlamar.Contains(quien.Rol) || quien.Base is null)
            throw new ReglaDeNegocioException("llamado.rolNoLlama", "Este rol no hace llamados desde la línea.");
        if (string.IsNullOrWhiteSpace(texto)) throw new ReglaDeNegocioException("llamado.indiqueQuePasa", "Indique qué pasa.");
        return new Llamado
        {
            Id = id, Base = quien.Base.Value, Puesto = quien.Puesto ?? "", Cabina = cabina, Texto = texto.Trim(),
            Estado = EstadoLlamado.Abierto, CreadoPor = quien.Id, NombreCreador = quien.Nombre, Hora = hora,
        };
    }

    public void Atender(Usuario quien, DateTimeOffset hora)
    {
        if (Estado != EstadoLlamado.Abierto)
            throw new ReglaDeNegocioException("llamado.yaAtendido", "Ese llamado ya fue atendido.", new
            {
                nombre = NombreAtendio ?? "",
                hora = HoraAtencion?.ToString("O") ?? "",
            });
        var puede = quien.Rol == Rol.Supervisor || (quien.Rol == Rol.Inspector && quien.Base == Base);
        if (!puede) throw new ReglaDeNegocioException("llamado.quienAtiende", "Lo atiende el inspector de la base o el supervisor.");
        Estado = EstadoLlamado.Atendido;
        AtendidoPor = quien.Id;
        NombreAtendio = quien.Nombre;
        HoraAtencion = hora;
    }
}
