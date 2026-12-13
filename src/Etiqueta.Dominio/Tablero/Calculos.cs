namespace Etiqueta.Dominio.Tablero;

// Cálculos del tablero del supervisor. Son funciones puras: reciben hechos y devuelven números,
// para poder probarlas sin base de datos y explicarlas en una línea cada una.

public sealed record HechoDefecto(
    Guid Id, string Cabina, int Secuencia, string Modelo, BaseLinea Base, string Problema,
    string? Pieza, string? Sistema, string? Puesto, DateTimeOffset CreadoEn)
{
    public string Donde => Pieza ?? Sistema ?? "";
}

public sealed record Rango(int Valor, int Minimo, int Maximo);

public sealed record Esperados(double Esperado, int Minimo, int Maximo);

// Seguidos: 3 carros seguidos de la secuencia. EnTreintaMinutos: 3 veces en 30 minutos.
public enum MotivoRepeticion { Seguidos, EnTreintaMinutos }

public sealed record Repeticion(BaseLinea Base, string Problema, string Donde, IReadOnlyList<string> Cabinas, MotivoRepeticion Motivo, DateTimeOffset Hora);

public sealed record CierreEnLote(string Sello, int Cantidad, DateTimeOffset Desde, DateTimeOffset Hasta);

public static class Pronostico
{
    // Supuesto del prototipo: 30 minutos de pausas repartidas en el turno (la planta debe confirmar las reales).
    public const int MinutosDePausa = 30;

    // Carros que se notificarán al final del turno, al ritmo de la última hora, con un rango que se
    // cierra a medida que avanza el turno. Mejora prevista: el rango sale del error histórico (p10–p90).
    public static Rango DelTurno(int notificados, double ritmoPorHora, int transcurridos, int duracion)
    {
        var restantes = Math.Max(0, duracion - transcurridos);
        var pausaRestante = MinutosDePausa * (double)restantes / duracion;
        var utiles = restantes - pausaRestante;
        var valor = (int)Math.Round(notificados + ritmoPorHora * utiles / 60, MidpointRounding.AwayFromZero);
        var margen = Math.Max(1, (int)Math.Round(4.0 * restantes / duracion, MidpointRounding.AwayFromZero));
        // Lo ya notificado no se desnotifica: el piso del rango es lo que ya salió.
        return new Rango(valor, Math.Max(notificados, valor - margen), valor + margen);
    }

    // Defectos que faltan por aparecer en el turno: el promedio entre lo normal y el ritmo de hoy,
    // por la fracción de turno que queda. En la primera hora el ritmo de hoy es poco fiable: solo lo normal.
    public static Esperados DefectosRestantes(double normalDelTurno, int hoy, int transcurridos, int duracion)
    {
        var restantes = Math.Max(0, duracion - transcurridos);
        var referencia = transcurridos < 60 ? normalDelTurno : (normalDelTurno + hoy * (double)duracion / transcurridos) / 2;
        var e = restantes / (double)duracion * referencia;
        return new Esperados(e, (int)Math.Floor(0.75 * e), (int)Math.Ceiling(1.25 * e));
    }
}

public static class Alertas
{
    // Regla del documento: hoy es al menos el doble de lo normal y la diferencia es de 2 o más. Se le suma
    // que no sea azar: con números chicos (4 frente a 1,4) eso pasa 1 de cada 20 turnos sin que nada cambie,
    // y el tablero revisa cientos de problemas por semana. Solo alarma si por azar pasaría menos del 1 % de las veces.
    // Después: CUSUM de Poisson o EWMA, que detectan un cambio sostenido desde el primer turno.
    public const double NivelDeAzar = 0.01;

    public static bool MasDeLoNormal(int hoy, double normal) =>
        hoy >= 2 * normal && hoy - normal >= 2 && ProbabilidadDeAlMenos(hoy, normal) < NivelDeAzar;

    // P(X >= k) para X ~ Poisson(lambda): qué tan raro sería ver k o más casos si nada cambió.
    public static double ProbabilidadDeAlMenos(int k, double lambda)
    {
        if (k <= 0) return 1;
        if (lambda <= 0) return 0;
        var termino = Math.Exp(-lambda);
        var acumulado = termino;
        for (var i = 1; i < k; i++)
        {
            termino *= lambda / i;
            acumulado += termino;
        }
        return Math.Max(0, 1 - acumulado);
    }

    // Lo normal para la mezcla de modelos de hoy: tasa histórica por carro de cada modelo por los carros
    // de ese modelo hoy. Así, más carros de un modelo que de por sí tiene más defectos no es una alarma.
    public static double NormalAjustado(IReadOnlyDictionary<string, double> tasaPorModelo, IReadOnlyDictionary<string, int> carrosHoy, double tasaGeneral) =>
        carrosHoy.Sum(m => (tasaPorModelo.TryGetValue(m.Key, out var t) ? t : tasaGeneral) * m.Value);

    // La frase «para decidir» al tocar un defecto del Pareto. Habla de puestos y modelos, nunca de personas.
    public static Mensaje ParaDecidir(IReadOnlyDictionary<string, int> porPuesto, IReadOnlyDictionary<string, int> porModelo, int hoy, double normal)
    {
        if (hoy <= 1.2 * normal) return Mensaje.De("decidir.normal", "Está dentro de lo normal a esta hora: no hace falta actuar.");
        var total = porPuesto.Values.Sum();
        var (puesto, enPuesto) = porPuesto.OrderByDescending(p => p.Value).Select(p => (p.Key, p.Value)).FirstOrDefault();
        if (total > 0 && enPuesto >= 0.6 * total)
            return Mensaje.De("decidir.puesto", $"Revisar {puesto}: ahí nace la mayoría ({enPuesto} de {total}). Revisar la pinza, el herramental o el ajuste de ese puesto.",
                new { puesto, enPuesto, total });
        var modelos = porModelo.Where(m => m.Value > 0).ToList();
        if (modelos.Count == 1 && hoy >= 2)
            return Mensaje.De("decidir.modelo", $"Todos son del {modelos[0].Key}: revisar el herramental o la pieza de ese modelo.", new { modelo = modelos[0].Key });
        return Mensaje.De("decidir.varios", "Viene de varios puestos y modelos: revisar el proceso de la base o el material del lote.");
    }

    // El mismo problema, en la misma pieza o sistema y base, en 3 carros seguidos de la secuencia o 3 veces en 30 minutos.
    public static IReadOnlyList<Repeticion> Repeticiones(IEnumerable<HechoDefecto> defectos)
    {
        var alertas = new List<Repeticion>();
        foreach (var grupo in defectos.GroupBy(d => (d.Base, d.Problema, d.Donde)))
        {
            var porCarro = grupo.GroupBy(d => d.Secuencia).Select(g => g.OrderBy(d => d.CreadoEn).First()).ToList();

            var porSecuencia = porCarro.OrderBy(d => d.Secuencia).ToList();
            var seguidos = false;
            for (var i = 0; i + 2 < porSecuencia.Count && !seguidos; i++)
            {
                if (porSecuencia[i + 1].Secuencia == porSecuencia[i].Secuencia + 1 && porSecuencia[i + 2].Secuencia == porSecuencia[i].Secuencia + 2)
                {
                    var tres = porSecuencia.Skip(i).Take(3).ToList();
                    alertas.Add(new Repeticion(grupo.Key.Base, grupo.Key.Problema, grupo.Key.Donde, tres.Select(d => d.Cabina).ToList(),
                        MotivoRepeticion.Seguidos, tres.Max(d => d.CreadoEn)));
                    seguidos = true;
                }
            }
            if (seguidos) continue;

            var porHora = porCarro.OrderBy(d => d.CreadoEn).ToList();
            for (var i = 0; i + 2 < porHora.Count; i++)
            {
                if (porHora[i + 2].CreadoEn - porHora[i].CreadoEn <= TimeSpan.FromMinutes(30))
                {
                    var tres = porHora.Skip(i).Take(3).ToList();
                    alertas.Add(new Repeticion(grupo.Key.Base, grupo.Key.Problema, grupo.Key.Donde, tres.Select(d => d.Cabina).ToList(),
                        MotivoRepeticion.EnTreintaMinutos, tres[^1].CreadoEn));
                    break;
                }
            }
        }
        return alertas.OrderBy(a => a.Hora).ToList();
    }

    // Cierre en lote: el mismo puesto pone 3 o más sellos en 10 minutos justo antes de que termine el turno
    // (en los últimos 15). Es la firma de quien cierra todo al final sin haber retocado. Un rato de mucho
    // trabajo en mitad del turno no cuenta: pasa por azar y daría falsas alarmas. Se reporta el puesto, no la persona.
    public static IReadOnlyList<CierreEnLote> CierresEnLote(IEnumerable<(string Sello, DateTimeOffset Hora)> sellos, int minimo = 3, int minutos = 10)
    {
        var lotes = new List<CierreEnLote>();
        foreach (var grupo in sellos.GroupBy(s => s.Sello))
        {
            var horas = grupo.Select(s => s.Hora).Order().ToList();
            var i = 0;
            while (i < horas.Count)
            {
                var j = i;
                while (j + 1 < horas.Count && horas[j + 1] - horas[i] <= TimeSpan.FromMinutes(minutos)) j++;
                var finDelTurno = Turnos.En(horas[j])?.Fin;
                var alFinal = finDelTurno is { } f && f - horas[j] <= TimeSpan.FromMinutes(15);
                if (j - i + 1 >= minimo && alFinal)
                {
                    lotes.Add(new CierreEnLote(grupo.Key, j - i + 1, horas[i], horas[j]));
                    i = j + 1;
                }
                else i++;
            }
        }
        return lotes.OrderBy(l => l.Desde).ToList();
    }
}
