using Etiqueta.Dominio;

namespace Etiqueta.Sembrador;

// Tiempo laboral de la planta: lunes a sábado, de 5:00 a 22:50 (turnos A y B seguidos), en Bogotá.
// El simulador cuenta las duraciones en minutos laborales: un carro que entra a Ensamble a las 22:40
// sigue a las 5:00 del día siguiente, como en la planta. Así ningún registro cae de noche.
public sealed class Calendario
{
    public static readonly TimeSpan Bogota = TimeSpan.FromHours(-5);
    private static readonly TimeOnly Abre = new(5, 0), Cierra = new(22, 50);

    private readonly List<(DateTimeOffset Inicio, DateTimeOffset Fin, double Acumulado)> intervalos = [];
    private readonly List<DateOnly> diasHabiles = [];

    public Calendario(DateOnly desde, DateOnly hasta)
    {
        double acumulado = 0;
        for (var d = desde; d <= hasta; d = d.AddDays(1))
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) continue;
            var inicio = new DateTimeOffset(d.ToDateTime(Abre), Bogota);
            var fin = new DateTimeOffset(d.ToDateTime(Cierra), Bogota);
            intervalos.Add((inicio, fin, acumulado));
            acumulado += (fin - inicio).TotalMinutes;
            diasHabiles.Add(d);
        }
    }

    public IReadOnlyList<DateOnly> DiasHabiles => diasHabiles;

    // Minuto laboral de un instante. Un instante fuera de turno cuenta como el inicio del siguiente turno.
    public double Laboral(DateTimeOffset t)
    {
        foreach (var (inicio, fin, acumulado) in intervalos)
        {
            if (t < inicio) return acumulado;
            if (t <= fin) return acumulado + (t - inicio).TotalMinutes;
        }
        var ultimo = intervalos[^1];
        return ultimo.Acumulado + (ultimo.Fin - ultimo.Inicio).TotalMinutes;
    }

    public DateTimeOffset Instante(double laboral)
    {
        foreach (var (inicio, fin, acumulado) in intervalos)
        {
            var duracion = (fin - inicio).TotalMinutes;
            if (laboral <= acumulado + duracion) return inicio.AddMinutes(Math.Max(0, laboral - acumulado));
        }
        return intervalos[^1].Fin;
    }

    // Día hábil relativo a hoy: 0 hoy, -1 el día hábil anterior. Los patrones P1 a P5 se definen así.
    public int DiaRelativo(DateTimeOffset t, DateOnly hoy)
    {
        var dia = DateOnly.FromDateTime(t.ToOffset(Bogota).DateTime);
        var i = diasHabiles.IndexOf(dia);
        var j = diasHabiles.IndexOf(hoy);
        return i >= 0 && j >= 0 ? i - j : dia.DayNumber - hoy.DayNumber;
    }

    public static string? TurnoDe(DateTimeOffset t) => Turnos.En(t)?.Id;
}

// Azar determinista: la misma semilla da siempre los mismos datos.
public sealed class Azar(int semilla)
{
    private readonly Random r = new(semilla);

    public double Uniforme(double a, double b) => a + r.NextDouble() * (b - a);
    public int Entero(int a, int b) => r.Next(a, b + 1);
    public bool Probabilidad(double p) => r.NextDouble() < p;
    public double Normal(double media, double desvio)
    {
        var u1 = 1 - r.NextDouble();
        var u2 = r.NextDouble();
        return media + desvio * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }

    // Lognormal con el 90 % de los valores entre min y max: los tiempos de espera reales tienen cola larga.
    public double LogNormal(double min, double max)
    {
        var mediana = Math.Sqrt(min * max);
        var sigma = Math.Log(max / min) / (2 * 1.645);
        return Math.Clamp(mediana * Math.Exp(sigma * Normal(0, 1)), min * 0.5, max * 2);
    }

    public int Poisson(double lambda)
    {
        if (lambda <= 0) return 0;
        var l = Math.Exp(-lambda);
        var k = 0;
        var p = 1.0;
        do { k++; p *= r.NextDouble(); } while (p > l);
        return k - 1;
    }

    public T Elegir<T>(IReadOnlyList<(T Valor, double Peso)> opciones)
    {
        var total = opciones.Sum(o => o.Peso);
        var x = r.NextDouble() * total;
        foreach (var (valor, peso) in opciones)
        {
            if (x < peso) return valor;
            x -= peso;
        }
        return opciones[^1].Valor;
    }
}
