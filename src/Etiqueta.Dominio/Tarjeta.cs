using System.Text.RegularExpressions;

namespace Etiqueta.Dominio;

public enum EstadoTarjeta { Libre, Asignada, Perdida, Danada }

public sealed record AsignacionTarjeta(string Cabina, DateTimeOffset Desde, DateTimeOffset? Hasta);

// La tarjeta reutilizable de PVC con QR y NFC. Lleva solo su número: el vínculo con el carro vive aquí,
// con su historia, y se cierra al certificar. Así la misma tarjeta sirve para cientos de carros.
public sealed partial class Tarjeta
{
    private readonly List<AsignacionTarjeta> asignaciones = [];

    public string Numero { get; private set; } = "";
    public string? UidNfc { get; private set; }
    public EstadoTarjeta Estado { get; private set; }
    public string? CabinaActual { get; private set; }
    public DateTimeOffset? UltimaLectura { get; private set; }
    public uint Version { get; private set; }
    public IReadOnlyList<AsignacionTarjeta> Asignaciones => asignaciones;

    [GeneratedRegex(@"^T-\d{4}$")]
    private static partial Regex Formato();

    // Número de serie de fábrica del chip: 4, 7 o 10 bytes en hexadecimal (el NTAG215 trae 7).
    [GeneratedRegex(@"^[0-9A-F]{8,20}$")]
    private static partial Regex FormatoChip();

    private Tarjeta() { }

    public Tarjeta(string numero, string? uidNfc)
    {
        if (!Formato().IsMatch(numero ?? "")) throw new ReglaDeNegocioException("tarjeta.formato", $"«{numero}» no es un número de tarjeta (T-0000).", new { numero });
        Numero = numero!;
        UidNfc = uidNfc is null ? null : NormalizarChip(uidNfc);
        Estado = EstadoTarjeta.Libre;
    }

    // Antes de buscar el carro se verifica que la tarjeta se pueda usar; si no, se dice por qué.
    public void ExigirLibre()
    {
        switch (Estado)
        {
            case EstadoTarjeta.Asignada: throw new ReglaDeNegocioException("tarjeta.yaAsignada", $"La tarjeta {Numero} ya está asignada a la cabina {CabinaActual}.", new { numero = Numero, cabina = CabinaActual });
            case EstadoTarjeta.Danada: throw new ReglaDeNegocioException("tarjeta.danadaRetirela", $"La tarjeta {Numero} está dañada: retírela.", new { numero = Numero });
            case EstadoTarjeta.Perdida: throw new ReglaDeNegocioException("tarjeta.perdida", $"La tarjeta {Numero} figura como perdida. Llévela al supervisor.", new { numero = Numero });
        }
    }

    public void Asignar(string cabina, DateTimeOffset hora)
    {
        ExigirLibre();
        Estado = EstadoTarjeta.Asignada;
        CabinaActual = cabina;
        UltimaLectura = hora;
        asignaciones.Add(new AsignacionTarjeta(cabina, hora, null));
    }

    public void Liberar(DateTimeOffset hora)
    {
        if (Estado != EstadoTarjeta.Asignada) throw new ReglaDeNegocioException("tarjeta.noAsignada", $"La tarjeta {Numero} no está asignada.", new { numero = Numero });
        CerrarAsignacion(hora);
        Estado = EstadoTarjeta.Libre;
    }

    // El celular lo entrega como «04A2…» o «04:a2:…»: se guarda siempre igual, en mayúscula y sin separadores.
    public static string NormalizarChip(string? chip)
    {
        var limpio = (chip ?? "").Replace(":", "").Replace(" ", "").Trim().ToUpperInvariant();
        if (!FormatoChip().IsMatch(limpio)) throw new ReglaDeNegocioException("tarjeta.chipFormato", $"«{chip}» no es el número de serie de un chip NFC.", new { chip });
        return limpio;
    }

    // Al programar la tarjeta se registra el chip que lleva. Desde ahí, una lectura NFC con otro chip es una copia.
    // Si la tarjeta se reimprime con un chip nuevo, el nuevo reemplaza al anterior.
    public void RegistrarChip(string chip) => UidNfc = NormalizarChip(chip);

    public void RegistrarLectura(DateTimeOffset hora)
    {
        if (UltimaLectura is null || hora > UltimaLectura) UltimaLectura = hora;
    }

    // Tarea programada: una tarjeta asignada que nadie lee en X días probablemente se perdió.
    public bool MarcarPerdidaSiNoSeLee(DateTimeOffset ahora, TimeSpan plazo)
    {
        if (Estado != EstadoTarjeta.Asignada || UltimaLectura is null || ahora - UltimaLectura <= plazo) return false;
        Estado = EstadoTarjeta.Perdida;
        return true;
    }

    // El supervisor cuelga una tarjeta nueva en el mismo carro. El historial es del carro: no se pierde nada.
    public static string Reemplazar(Tarjeta vieja, Tarjeta nueva, DateTimeOffset hora)
    {
        if (vieja.Estado is not (EstadoTarjeta.Asignada or EstadoTarjeta.Perdida) || vieja.CabinaActual is null)
            throw new ReglaDeNegocioException("tarjeta.sinCarroQueReemplazar", $"La tarjeta {vieja.Numero} no tiene carro que reemplazar.", new { numero = vieja.Numero });
        var cabina = vieja.CabinaActual;
        vieja.CerrarAsignacion(hora);
        vieja.Estado = EstadoTarjeta.Perdida;
        nueva.Asignar(cabina, hora);
        return cabina;
    }

    public void MarcarDanada(DateTimeOffset hora)
    {
        if (Estado == EstadoTarjeta.Asignada)
            throw new ReglaDeNegocioException("tarjeta.enUnCarro", $"La tarjeta {Numero} está en un carro: reemplácela primero.", new { numero = Numero });
        Estado = EstadoTarjeta.Danada;
    }

    private void CerrarAsignacion(DateTimeOffset hora)
    {
        var i = asignaciones.FindLastIndex(a => a.Hasta is null);
        if (i >= 0) asignaciones[i] = asignaciones[i] with { Hasta = hora };
        CabinaActual = null;
    }
}
