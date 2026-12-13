namespace Etiqueta.Dominio;

// Turnos de la planta en America/Bogota (UTC-5, sin horario de verano):
// A de 5:00 a 13:55 y B de 13:55 a 22:50. Entre las 22:50 y las 5:00 no hay turno.
// Supuesto del prototipo: se trabaja de lunes a sábado (la planta debe confirmar el calendario real).
// El servidor corre en UTC: la hora siempre se convierte aquí, nunca con DateTime.Now.
public static class Turnos
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    private static readonly TimeOnly InicioA = new(5, 0), InicioB = new(13, 55), FinB = new(22, 50);

    public static Turno? En(DateTimeOffset instante)
    {
        var local = TimeZoneInfo.ConvertTime(instante, Bogota);
        var dia = DateOnly.FromDateTime(local.DateTime);
        var hora = TimeOnly.FromDateTime(local.DateTime);
        if (dia.DayOfWeek == DayOfWeek.Sunday) return null;
        if (hora >= InicioA && hora < InicioB) return new("A", dia, Marca(dia, InicioA, local.Offset), Marca(dia, InicioB, local.Offset));
        if (hora >= InicioB && hora < FinB) return new("B", dia, Marca(dia, InicioB, local.Offset), Marca(dia, FinB, local.Offset));
        return null;
    }

    // La sesión firma hasta que termina el turno. Fuera de turno, hasta que empieza el turno A.
    public static DateTimeOffset FinDeSesion(DateTimeOffset instante)
    {
        if (En(instante) is { } turno) return turno.Fin;
        var local = TimeZoneInfo.ConvertTime(instante, Bogota);
        var dia = DateOnly.FromDateTime(local.DateTime);
        if (TimeOnly.FromDateTime(local.DateTime) >= FinB) dia = dia.AddDays(1);
        if (dia.DayOfWeek == DayOfWeek.Sunday) dia = dia.AddDays(1);
        return Marca(dia, InicioA, local.Offset);
    }

    private static readonly TimeSpan HoraBogota = TimeSpan.FromHours(-5);

    public static Turno De(DateOnly dia, string id) => id == "A"
        ? new("A", dia, Marca(dia, InicioA, HoraBogota), Marca(dia, InicioB, HoraBogota))
        : new("B", dia, Marca(dia, InicioB, HoraBogota), Marca(dia, FinB, HoraBogota));

    // La planta trabaja de lunes a sábado.
    public static DateOnly DiaHabilAnterior(DateOnly d)
    {
        d = d.AddDays(-1);
        return d.DayOfWeek == DayOfWeek.Sunday ? d.AddDays(-1) : d;
    }

    public static Turno Anterior(Turno t) => t.Id == "B" ? De(t.Dia, "A") : De(DiaHabilAnterior(t.Dia), "B");

    // El turno que está corriendo o, fuera de turno, el último que terminó.
    public static Turno ActualOUltimo(DateTimeOffset instante)
    {
        if (En(instante) is { } t) return t;
        var local = TimeZoneInfo.ConvertTime(instante, Bogota);
        var dia = DateOnly.FromDateTime(local.DateTime);
        if (TimeOnly.FromDateTime(local.DateTime) < InicioA || dia.DayOfWeek == DayOfWeek.Sunday) dia = DiaHabilAnterior(dia);
        return De(dia, "B");
    }

    // Los n turnos anteriores del mismo tipo (A con A, B con B): la base de «lo normal a esta hora».
    public static IEnumerable<Turno> AnterioresIguales(Turno t, int n)
    {
        var dia = t.Dia;
        for (var i = 0; i < n; i++)
        {
            dia = DiaHabilAnterior(dia);
            yield return De(dia, t.Id);
        }
    }

    private static DateTimeOffset Marca(DateOnly dia, TimeOnly hora, TimeSpan desfase) => new(dia.ToDateTime(hora), desfase);
}

public sealed record Turno(string Id, DateOnly Dia, DateTimeOffset Inicio, DateTimeOffset Fin)
{
    public int DuracionMinutos => (int)(Fin - Inicio).TotalMinutes;
    public int Transcurridos(DateTimeOffset ahora) => (int)(ahora - Inicio).TotalMinutes;
    public int Restantes(DateTimeOffset ahora) => (int)(Fin - ahora).TotalMinutes;
}
