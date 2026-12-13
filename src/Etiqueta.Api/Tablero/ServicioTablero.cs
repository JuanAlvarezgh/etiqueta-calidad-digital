using System.Globalization;
using Etiqueta.Dominio;
using Etiqueta.Dominio.Tablero;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Etiqueta.Api.Tablero;

// Tablero del supervisor. Ventana: el turno actual, desde su inicio hasta ahora. «Lo normal a esta hora»
// es el promedio de los últimos 20 turnos iguales (A con A, B con B) contados hasta el mismo minuto.
// Nunca hay datos por persona: solo bases, puestos, modelos y problemas.
public sealed class ServicioTablero(ContextoEtiqueta db, TimeProvider reloj, IMemoryCache cache, IConfiguration configuracion)
{
    private const int TurnosDeReferencia = 20;
    private const int DiasDeHistoria = 50;

    private sealed record Cert(string Cabina, int Secuencia, string Modelo, DateTimeOffset Hora, bool ConDefectos,
        DateTimeOffset? Pesd, DateTimeOffset? Madc, DateTimeOffset? Ficha);
    private sealed record Def(HechoDefecto H, DateTimeOffset? Recuperado, string? Sello);
    private sealed record Paso(DateTimeOffset Hora, string Modelo);
    private sealed record FilaDefecto(Guid Id, string Cabina, int Secuencia, string Modelo, BaseLinea Base, string Problema, string? Pieza, string? Sistema,
        string? PuestoOrigen, DateTimeOffset CreadoEn, DateTimeOffset? HoraRecuperacion, string? SelloRecuperacion)
    {
        public Def AHecho() => new(new HechoDefecto(Id, Cabina, Secuencia, Modelo, Base, Problema, Pieza, Sistema, PuestoOrigen, CreadoEn), HoraRecuperacion, SelloRecuperacion);
    }

    // Hechos ordenados por hora: cada ventana se corta con búsqueda binaria, no recorriendo todo.
    private sealed class Hechos
    {
        public required Cert[] Certs;
        public required Def[] Defectos;
        public required Def[] Recuperaciones;
        public required (DateTimeOffset Hora, BaseLinea Base)[] Llamados;
        // Carros que pasaron por cada base (su Vo. Bo.): el denominador correcto para los defectos de esa base.
        public required Dictionary<BaseLinea, Paso[]> Pasos;

        // Une dos tramos consecutivos (la historia y el turno): todo lo del primero es anterior al segundo.
        public static Hechos Unir(Hechos a, Hechos b) => new()
        {
            Certs = [.. a.Certs, .. b.Certs],
            Defectos = [.. a.Defectos, .. b.Defectos],
            Recuperaciones = [.. a.Recuperaciones, .. b.Recuperaciones],
            Llamados = [.. a.Llamados, .. b.Llamados],
            Pasos = a.Pasos.Keys.Union(b.Pasos.Keys).ToDictionary(k => k,
                k => (Paso[])[.. a.Pasos.GetValueOrDefault(k) ?? [], .. b.Pasos.GetValueOrDefault(k) ?? []]),
        };

        public ArraySegment<Cert> CertsEn(DateTimeOffset a, DateTimeOffset b) => Corte(Certs, x => x.Hora, a, b);
        public ArraySegment<Def> DefectosEn(DateTimeOffset a, DateTimeOffset b) => Corte(Defectos, x => x.H.CreadoEn, a, b);
        public ArraySegment<Def> RecuperadosEn(DateTimeOffset a, DateTimeOffset b) => Corte(Recuperaciones, x => x.Recuperado!.Value, a, b);
        public int LlamadosEn(DateTimeOffset a, DateTimeOffset b) => Corte(Llamados, x => x.Hora, a, b).Count;

        public Dictionary<string, int> PasosPorModelo(BaseLinea b, DateTimeOffset desde, DateTimeOffset hasta) =>
            Pasos.TryGetValue(b, out var pasos)
                ? Corte(pasos, x => x.Hora, desde, hasta).GroupBy(x => x.Modelo).ToDictionary(g => g.Key, g => g.Count())
                : [];

        private static ArraySegment<T> Corte<T>(T[] lista, Func<T, DateTimeOffset> hora, DateTimeOffset a, DateTimeOffset b)
        {
            int Primero(DateTimeOffset t)
            {
                int lo = 0, hi = lista.Length;
                while (lo < hi)
                {
                    var m = (lo + hi) / 2;
                    if (hora(lista[m]) < t) lo = m + 1; else hi = m;
                }
                return lo;
            }
            var i = Primero(a);
            return new ArraySegment<T>(lista, i, Math.Max(0, Primero(b) - i));
        }
    }

    private sealed record Contexto(Turno Turno, DateTimeOffset Hasta, int Transcurridos, bool Anterior, Hechos Hechos, List<Turno> Referencia)
    {
        public DateTimeOffset HastaEn(Turno t) => t.Inicio.AddMinutes(Transcurridos);
    }

    // ---------------------------------------------------------------- Carga

    private async Task<Contexto> ContextoAsync(bool anterior)
    {
        var ahora = reloj.GetUtcNow();
        var turno = Turnos.ActualOUltimo(ahora);
        var enCurso = Turnos.En(ahora) is not null;
        if (anterior) turno = Turnos.Anterior(turno);
        var completo = anterior || !enCurso;
        var hasta = completo ? turno.Fin : ahora;
        var transcurridos = Math.Clamp((int)(hasta - turno.Inicio).TotalMinutes, 1, turno.DuracionMinutos);

        // La historia (hasta el inicio del turno que se mira) no cambia: se guarda 10 minutos.
        // El turno se carga siempre en vivo, para que un reporte aparezca en el tablero en menos de 1 s.
        var desde = turno.Inicio.AddDays(-DiasDeHistoria * 7 / 6.0 - 3);
        var historia = await cache.GetOrCreateAsync($"hechos:{turno.Inicio:O}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await CargarAsync(desde, turno.Inicio);
        });
        var hechos = Hechos.Unir(historia!, await CargarAsync(turno.Inicio, ahora));
        var referencia = ConDatos(Turnos.AnterioresIguales(turno, TurnosDeReferencia + 10), hechos).Take(TurnosDeReferencia).ToList();
        return new Contexto(turno, hasta, transcurridos, anterior || !enCurso, hechos, referencia);
    }

    // Carga un tramo [desde, hasta). Cada hecho cae en un solo tramo según su propia hora.
    private async Task<Hechos> CargarAsync(DateTimeOffset desde, DateTimeOffset hasta)
    {
        var certs = await db.Carros.AsNoTracking()
            .Where(c => c.Certificacion != null && c.Certificacion.Hora >= desde && c.Certificacion.Hora < hasta)
            .Select(c => new Cert(c.Cabina, c.Secuencia, c.Modelo, c.Certificacion!.Hora,
                c.Defectos.Any(d => d.Estado != EstadoDefecto.Anulado),
                c.VoBos.Where(v => v.Recuadro == Recuadro.Pesd).Select(v => (DateTimeOffset?)v.Hora).FirstOrDefault(),
                c.VoBos.Where(v => v.Recuadro == Recuadro.Madc).Select(v => (DateTimeOffset?)v.Hora).FirstOrDefault(),
                c.Ficha.Select(f => (DateTimeOffset?)f.Hora).Min()))
            .ToListAsync();

        IQueryable<FilaDefecto> Consulta(System.Linq.Expressions.Expression<Func<Defecto, bool>> filtro) =>
            from d in db.Defectos.AsNoTracking().Where(filtro)
            join c in db.Carros.AsNoTracking() on EF.Property<string>(d, "cabina") equals c.Cabina
            where d.Estado != EstadoDefecto.Anulado
            select new FilaDefecto(d.Id, c.Cabina, c.Secuencia, c.Modelo, d.Base, d.Problema, d.Ubicacion.Pieza, d.Ubicacion.Sistema, d.PuestoOrigen, d.CreadoEn, d.HoraRecuperacion, d.SelloRecuperacion);
        var creados = await Consulta(d => d.CreadoEn >= desde && d.CreadoEn < hasta).ToListAsync();
        var recuperados = await Consulta(d => d.HoraRecuperacion >= desde && d.HoraRecuperacion < hasta).ToListAsync();

        var llamados = await db.Llamados.AsNoTracking().Where(l => l.Hora >= desde && l.Hora < hasta).Select(l => new { l.Hora, l.Base }).ToListAsync();

        Recuadro[] deBase = [Recuadro.Soldadura, Recuadro.Pintura, Recuadro.Ensamble, Recuadro.Madc];
        var pasos = await db.Carros.AsNoTracking()
            .SelectMany(c => c.VoBos.Where(v => v.Hora >= desde && v.Hora < hasta && deBase.Contains(v.Recuadro)).Select(v => new { c.Modelo, v.Recuadro, v.Hora }))
            .ToListAsync();

        return new Hechos
        {
            Certs = [.. certs.OrderBy(c => c.Hora)],
            Defectos = [.. creados.Select(d => d.AHecho()).OrderBy(d => d.H.CreadoEn)],
            Recuperaciones = [.. recuperados.Select(d => d.AHecho()).OrderBy(d => d.Recuperado)],
            Llamados = [.. llamados.Select(l => (l.Hora, l.Base)).OrderBy(l => l.Hora)],
            Pasos = pasos.GroupBy(x => Recuadros.BaseDe(x.Recuadro) ?? BaseLinea.Madc)
                .ToDictionary(g => g.Key, g => g.Select(x => new Paso(x.Hora, x.Modelo)).OrderBy(x => x.Hora).ToArray()),
        };
    }

    // Un turno sin carros notificados no cuenta para lo normal (antes de la historia, o un día sin producción).
    private static IEnumerable<Turno> ConDatos(IEnumerable<Turno> turnos, Hechos h) => turnos.Where(t => h.CertsEn(t.Inicio, t.Fin).Any());

    private CabeceraTablero Cabecera(Contexto c) => new(
        new TurnoTableroDto(c.Turno.Id, c.Turno.Dia, c.Turno.Inicio, c.Turno.Fin, c.Hasta, c.Transcurridos, c.Turno.DuracionMinutos, c.Anterior, c.Referencia.Count),
        configuracion.GetValue("Tablero:DatosSinteticos", true));

    private static double Promedio(IEnumerable<double> valores)
    {
        var lista = valores.ToList();
        return lista.Count == 0 ? 0 : lista.Average();
    }

    private double NormalAEstaHora(Contexto c, Func<Turno, DateTimeOffset, double> medida) =>
        Promedio(c.Referencia.Select(t => medida(t, c.HastaEn(t))));

    // ---------------------------------------------------------------- 1. Conteos

    public async Task<ConteosDto> ConteosAsync(bool anterior)
    {
        var c = await ContextoAsync(anterior);
        var h = c.Hechos;
        var certs = h.CertsEn(c.Turno.Inicio, c.Hasta).ToList();
        var defectos = h.DefectosEn(c.Turno.Inicio, c.Hasta).ToList();

        var enLinea = await db.Carros.AsNoTracking().Where(x => x.TarjetaActual != null && x.Certificacion == null)
            .GroupBy(x => x.Ubicacion).Select(g => new UbicacionDto(g.Key, g.Count())).ToListAsync();
        var llamadosAbiertos = await db.Llamados.CountAsync(l => l.Estado == EstadoLlamado.Abierto);

        var porBase = new[] { BaseLinea.Soldadura, BaseLinea.Pintura, BaseLinea.Ensamble, BaseLinea.Madc }
            .Select(b => new BaseDto(b, defectos.Count(d => d.H.Base == b), NormalAEstaHora(c, (t, hasta) => h.DefectosEn(t.Inicio, hasta).Count(d => d.H.Base == b))))
            .ToList();

        return new ConteosDto(Cabecera(c),
            certs.Count, NormalAEstaHora(c, (t, hasta) => h.CertsEn(t.Inicio, hasta).Count()),
            certs.Count(x => !x.ConDefectos),
            defectos.Count, NormalAEstaHora(c, (t, hasta) => h.DefectosEn(t.Inicio, hasta).Count()),
            [.. enLinea.OrderBy(u => u.Ubicacion)], llamadosAbiertos, PorHora(c, certs), porBase);
    }

    // Carros por hora del turno; las horas que faltan se proyectan al ritmo actual, descontando pausas.
    private List<HoraDto> PorHora(Contexto c, List<Cert> certs)
    {
        var ritmo = RitmoPorHora(c, certs);
        var horas = new List<HoraDto>();
        for (var inicio = c.Turno.Inicio; inicio < c.Turno.Fin; inicio = inicio.AddHours(1))
        {
            var fin = inicio.AddHours(1) < c.Turno.Fin ? inicio.AddHours(1) : c.Turno.Fin;
            var desplazamiento = inicio - c.Turno.Inicio;
            var normal = Promedio(c.Referencia.Select(t => (double)c.Hechos.CertsEn(t.Inicio + desplazamiento, t.Inicio + desplazamiento + (fin - inicio)).Count()));
            var etiqueta = inicio.ToOffset(TimeSpan.FromHours(-5)).ToString("H:mm");
            if (fin <= c.Hasta) horas.Add(new HoraDto(etiqueta, certs.Count(x => x.Hora >= inicio && x.Hora < fin), normal, null));
            else if (inicio < c.Hasta)
            {
                var real = certs.Count(x => x.Hora >= inicio);
                var faltan = (fin - c.Hasta).TotalMinutes;
                horas.Add(new HoraDto(etiqueta, real, normal, real + ritmo * faltan / 60 * (1 - Pronostico.MinutosDePausa / (double)c.Turno.DuracionMinutos)));
            }
            else horas.Add(new HoraDto(etiqueta, null, normal, ritmo * (fin - inicio).TotalMinutes / 60 * (1 - Pronostico.MinutosDePausa / (double)c.Turno.DuracionMinutos)));
        }
        return horas;
    }

    private static double RitmoPorHora(Contexto c, List<Cert> certs)
    {
        if (c.Transcurridos >= 60) return certs.Count(x => x.Hora >= c.Hasta.AddHours(-1));
        return certs.Count * 60.0 / Math.Max(1, c.Transcurridos);
    }

    // ---------------------------------------------------------------- 2. Trazabilidad

    public async Task<TrazabilidadDto> TrazabilidadAsync(bool anterior)
    {
        var c = await ContextoAsync(anterior);
        var h = c.Hechos;
        var defectos = h.DefectosEn(c.Turno.Inicio, c.Hasta).Select(d => d.H).ToList();
        var pareto = Pareto(c, defectos);
        var total = defectos.Count;
        var top = pareto.Take(3).Sum(p => p.Hoy);
        var resumen = total == 0
            ? Mensaje.De("tablero.sinDefectos", "Sin defectos en el turno.")
            : Mensaje.De("tablero.tresPrimeros", $"Los 3 primeros son {top} de {total} defectos.", new { top, total });

        var alertas = await cache.GetOrCreateAsync($"alertas:{c.Turno.Dia}:{c.Turno.Id}", e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return Task.FromResult(AlertasRecientes(c));
        }) ?? [];

        return new TrazabilidadDto(Cabecera(c), pareto, resumen, Esperas(c),
            Alertas.Repeticiones(defectos).Select(r => new RepeticionDto(r.Base, r.Problema, r.Donde, r.Cabinas, r.Motivo, r.Hora)).ToList(),
            defectos.Where(d => d.Pieza is not null).GroupBy(d => (d.Base, d.Pieza!)).Select(g => new CalorDto(g.Key.Base, g.Key.Item2, g.Count())).OrderByDescending(x => x.Cantidad).ToList(),
            alertas);
    }

    private List<ParetoDto> Pareto(Contexto c, List<HechoDefecto> defectos)
    {
        return defectos.GroupBy(d => (d.Base, d.Problema))
            .Select(g =>
            {
                var carrosHoy = c.Hechos.PasosPorModelo(g.Key.Base, c.Turno.Inicio, c.Hasta);
                var normal = NormalAjustado(c, g.Key, carrosHoy, (t, hasta) => (t.Inicio, hasta));
                var porPuesto = g.GroupBy(d => d.Puesto ?? "sin puesto").Select(x => new ConteoDto(x.Key, x.Count())).OrderByDescending(x => x.Cantidad).ToList();
                var porModelo = g.GroupBy(d => d.Modelo).Select(x => new ConteoDto(x.Key, x.Count())).OrderByDescending(x => x.Cantidad).ToList();
                var hoy = g.Count();
                return new ParetoDto(g.Key.Base, g.Key.Problema, hoy, Math.Round(normal, 1), Alertas.MasDeLoNormal(hoy, normal), porPuesto, porModelo,
                    Alertas.ParaDecidir(porPuesto.ToDictionary(x => x.Nombre, x => x.Cantidad), porModelo.ToDictionary(x => x.Nombre, x => x.Cantidad), hoy, normal));
            })
            .OrderByDescending(p => p.Hoy).ThenBy(p => p.Problema).ToList();
    }

    // Lo normal de un problema para la mezcla de modelos de hoy: tasa por carro de cada modelo en los turnos de referencia.
    private double NormalAjustado(Contexto c, (BaseLinea Base, string Problema) clave, Dictionary<string, int> carrosHoy,
        Func<Turno, DateTimeOffset, (DateTimeOffset, DateTimeOffset)> ventana)
    {
        var carros = new Dictionary<string, int>();
        var casos = new Dictionary<string, int>();
        foreach (var t in c.Referencia)
        {
            var (a, b) = ventana(t, c.HastaEn(t));
            foreach (var (modelo, n) in c.Hechos.PasosPorModelo(clave.Base, a, b)) carros[modelo] = carros.GetValueOrDefault(modelo) + n;
            foreach (var d in c.Hechos.DefectosEn(a, b).Where(d => d.H.Base == clave.Base && d.H.Problema == clave.Problema))
                casos[d.H.Modelo] = casos.GetValueOrDefault(d.H.Modelo) + 1;
        }
        var totalCarros = carros.Values.Sum();
        var tasaGeneral = totalCarros == 0 ? 0 : casos.Values.Sum() / (double)totalCarros;
        var tasas = carros.Where(m => m.Value >= 30).ToDictionary(m => m.Key, m => casos.GetValueOrDefault(m.Key) / (double)m.Value);
        return Alertas.NormalAjustado(tasas, carrosHoy, tasaGeneral);
    }

    // Dónde espera más el carro, en minutos promedio dentro de la ventana, frente a lo normal.
    private List<EsperaDto> Esperas(Contexto c)
    {
        double? Recuperacion(BaseLinea b, DateTimeOffset a, DateTimeOffset z) => PromedioONulo(c.Hechos.RecuperadosEn(a, z)
            .Where(d => d.H.Base == b).Select(d => (d.Recuperado!.Value - d.H.CreadoEn).TotalMinutes));
        double? ColaMadc(DateTimeOffset a, DateTimeOffset z) => PromedioONulo(c.Hechos.CertsEn(a, z).Where(x => x.Pesd is not null && x.Madc is not null)
            .Select(x => ((x.Ficha is { } f && f < x.Madc ? f : x.Madc!.Value) - x.Pesd!.Value).TotalMinutes));
        double? TrabajoMadc(DateTimeOffset a, DateTimeOffset z) => PromedioONulo(c.Hechos.CertsEn(a, z).Where(x => x.Ficha is not null && x.Madc is not null)
            .Select(x => (x.Madc!.Value - x.Ficha!.Value).TotalMinutes));
        double? Firma(DateTimeOffset a, DateTimeOffset z) => PromedioONulo(c.Hechos.CertsEn(a, z).Where(x => x.Madc is not null)
            .Select(x => (x.Hora - x.Madc!.Value).TotalMinutes));

        EsperaDto Fila(EtapaEspera etapa, Func<DateTimeOffset, DateTimeOffset, double?> medida) =>
            new(etapa, Redondear(medida(c.Turno.Inicio, c.Hasta)),
                Redondear(PromedioONulo(c.Referencia.Select(t => medida(t.Inicio, c.HastaEn(t))).Where(v => v is not null).Select(v => v!.Value))));

        return
        [
            Fila(EtapaEspera.RecuperacionSoldadura, (a, z) => Recuperacion(BaseLinea.Soldadura, a, z)),
            Fila(EtapaEspera.RecuperacionPintura, (a, z) => Recuperacion(BaseLinea.Pintura, a, z)),
            Fila(EtapaEspera.RecuperacionEnsamble, (a, z) => Recuperacion(BaseLinea.Ensamble, a, z)),
            Fila(EtapaEspera.ColaMadc, ColaMadc),
            Fila(EtapaEspera.TrabajoMadc, TrabajoMadc),
            Fila(EtapaEspera.FirmaPagador, Firma),
        ];
    }

    private static double? PromedioONulo(IEnumerable<double> valores)
    {
        var lista = valores.ToList();
        return lista.Count == 0 ? null : lista.Average();
    }

    private static double? Redondear(double? v) => v is null ? null : Math.Round(v.Value, 0);

    // Alertas de los turnos completos de las últimas 3 semanas: más de lo normal (ajustado por mezcla),
    // falsas alarmas que la mezcla explica, repeticiones y cierres en lote. Son los patrones P1 a P5 a la vista.
    private List<AlertaDto> AlertasRecientes(Contexto c)
    {
        var alertas = new List<AlertaDto>();
        var turnos = new List<Turno>();
        // Los turnos completos: el que se está viendo si ya terminó, y los 42 anteriores (3 semanas).
        if (c.Anterior) turnos.Add(c.Turno);
        for (var t = Turnos.Anterior(c.Turno); turnos.Count < 42; t = Turnos.Anterior(t)) turnos.Add(t);

        foreach (var t in turnos)
        {
            var certs = c.Hechos.CertsEn(t.Inicio, t.Fin).ToList();
            if (certs.Count == 0) continue;
            var referencia = ConDatos(Turnos.AnterioresIguales(t, TurnosDeReferencia + 10), c.Hechos).Take(TurnosDeReferencia).ToList();
            if (referencia.Count < 5) continue;
            var ctx = c with { Turno = t, Hasta = t.Fin, Transcurridos = t.DuracionMinutos, Referencia = referencia };
            var defectos = c.Hechos.DefectosEn(t.Inicio, t.Fin).Select(d => d.H).ToList();

            foreach (var g in defectos.GroupBy(d => (d.Base, d.Problema)).Where(g => g.Count() >= 3))
            {
                var carrosHoy = c.Hechos.PasosPorModelo(g.Key.Base, t.Inicio, t.Fin);
                var ajustado = NormalAjustado(ctx, g.Key, carrosHoy, (r, _) => (r.Inicio, r.Fin));
                var crudo = Promedio(referencia.Select(r => (double)c.Hechos.DefectosEn(r.Inicio, r.Fin).Count(d => d.H.Base == g.Key.Base && d.H.Problema == g.Key.Problema)));
                var hoy = g.Count();
                if (Alertas.MasDeLoNormal(hoy, ajustado))
                {
                    var frase = Alertas.ParaDecidir(
                        g.GroupBy(d => d.Puesto ?? "sin puesto").ToDictionary(x => x.Key, x => x.Count()),
                        g.GroupBy(d => d.Modelo).ToDictionary(x => x.Key, x => x.Count()), hoy, ajustado);
                    alertas.Add(new AlertaDto(t.Dia, t.Id, TipoAlerta.MasDeLoNormal, Mensaje.De("alerta.masDeLoNormal",
                        $"{g.Key.Problema} en {NombreBase(g.Key.Base)}: {hoy}, lo normal es {ajustado:N1}.",
                        new { problema = g.Key.Problema, @base = g.Key.Base, hoy, normal = Math.Round(ajustado, 1) }), frase));
                }
                else if (Alertas.MasDeLoNormal(hoy, crudo))
                    alertas.Add(new AlertaDto(t.Dia, t.Id, TipoAlerta.FalsaAlarmaEvitada, Mensaje.De("alerta.falsaAlarma",
                        $"{g.Key.Problema} en {NombreBase(g.Key.Base)}: {hoy} frente a {crudo:N1} de costumbre, pero ese turno salieron más carros del modelo que más lo tiene: con esa mezcla se esperaban {ajustado:N1}. No hay cambio en el proceso.",
                        new { problema = g.Key.Problema, @base = g.Key.Base, hoy, costumbre = Math.Round(crudo, 1), esperado = Math.Round(ajustado, 1) })));
            }
            foreach (var r in Alertas.Repeticiones(defectos))
                alertas.Add(new AlertaDto(t.Dia, t.Id, TipoAlerta.Repeticion, Mensaje.De("alerta.repeticion",
                    $"{r.Problema} en {r.Donde} ({NombreBase(r.Base)}): {(r.Motivo == MotivoRepeticion.Seguidos ? "3 carros seguidos de la secuencia" : "3 veces en 30 minutos")}, cabinas {string.Join(", ", r.Cabinas)}.",
                    new { problema = r.Problema, donde = r.Donde, @base = r.Base, motivo = r.Motivo, cabinas = string.Join(", ", r.Cabinas) })));
            var sellos = c.Hechos.RecuperadosEn(t.Inicio, t.Fin).Where(d => d.Sello is not null).Select(d => (d.Sello!, d.Recuperado!.Value));
            foreach (var l in Alertas.CierresEnLote(sellos))
            {
                var (desde, hasta) = ($"{l.Desde.ToOffset(TimeSpan.FromHours(-5)):H:mm}", $"{l.Hasta.ToOffset(TimeSpan.FromHours(-5)):H:mm}");
                alertas.Add(new AlertaDto(t.Dia, t.Id, TipoAlerta.CierreEnLote, Mensaje.De("alerta.cierreEnLote",
                    $"El puesto {l.Sello} puso {l.Cantidad} sellos entre las {desde} y las {hasta}, al cierre del turno. Revisar que los retoques se hayan hecho.",
                    new { sello = l.Sello, cantidad = l.Cantidad, desde, hasta })));
            }
        }
        return alertas.OrderByDescending(a => a.Dia).ThenByDescending(a => a.Turno).Take(60).ToList();
    }

    private static string NombreBase(BaseLinea b) => b switch
    {
        BaseLinea.Soldadura => "soldadura", BaseLinea.Pintura => "pintura", BaseLinea.Ensamble => "ensamble",
        BaseLinea.ControlesFinales => "controles finales", _ => "MADC",
    };

    // ---------------------------------------------------------------- 3. Predicción y comparación

    public async Task<PrediccionDto> PrediccionAsync(bool anterior, string comparar)
    {
        var c = await ContextoAsync(anterior);
        var h = c.Hechos;
        var certs = h.CertsEn(c.Turno.Inicio, c.Hasta).ToList();
        var ritmo = RitmoPorHora(c, certs);
        var turno = Pronostico.DelTurno(certs.Count, ritmo, c.Transcurridos, c.Turno.DuracionMinutos);

        // El día: con el turno A se suma lo normal de un B completo; con el B, el A real de hoy.
        RangoDto dia;
        if (c.Turno.Id == "A")
        {
            var b = ConDatos(Turnos.AnterioresIguales(Turnos.De(c.Turno.Dia, "B"), TurnosDeReferencia + 10), h).Take(TurnosDeReferencia)
                .Select(t => (double)h.CertsEn(t.Inicio, t.Fin).Count()).DefaultIfEmpty(0).Average();
            dia = new RangoDto(turno.Valor + (int)Math.Round(b), turno.Minimo + (int)Math.Round(b) - 2, turno.Maximo + (int)Math.Round(b) + 2);
        }
        else
        {
            var a = Turnos.De(c.Turno.Dia, "A");
            var realA = h.CertsEn(a.Inicio, a.Fin).Count();
            dia = new RangoDto(realA + turno.Valor, realA + turno.Minimo, realA + turno.Maximo);
        }

        // Qué tan bien acertó: el mismo cálculo, ayer a esta misma hora, frente a lo que de verdad salió.
        AciertoDto? ayer = null;
        if (c.Referencia.FirstOrDefault() is { } y)
        {
            var hastaY = c.HastaEn(y);
            var certsY = h.CertsEn(y.Inicio, hastaY).ToList();
            var ritmoY = c.Transcurridos >= 60 ? certsY.Count(x => x.Hora >= hastaY.AddHours(-1)) : certsY.Count * 60.0 / Math.Max(1, c.Transcurridos);
            var p = Pronostico.DelTurno(certsY.Count, ritmoY, c.Transcurridos, y.DuracionMinutos);
            ayer = new AciertoDto(y.Dia, p.Valor, p.Minimo, p.Maximo, h.CertsEn(y.Inicio, y.Fin).Count());
        }

        var defectos = h.DefectosEn(c.Turno.Inicio, c.Hasta).Select(d => d.H).ToList();
        var pareto = Pareto(c, defectos);
        var esperados = pareto.Take(3).Select(p =>
        {
            var normalTurno = Promedio(c.Referencia.Select(t => (double)h.DefectosEn(t.Inicio, t.Fin).Count(d => d.H.Base == p.Base && d.H.Problema == p.Problema)));
            var e = Pronostico.DefectosRestantes(normalTurno, p.Hoy, c.Transcurridos, c.Turno.DuracionMinutos);
            return new EsperadoDto(p.Base, p.Problema, Math.Round(e.Esperado, 1), e.Minimo, e.Maximo);
        }).ToList();

        return new PrediccionDto(Cabecera(c), new RangoDto(turno.Valor, turno.Minimo, turno.Maximo), dia, ayer, Math.Round(ritmo, 1), esperados,
            pareto.Where(p => p.MasDeLoNormal).Select(p => new MasDeLoNormalDto(p.Base, p.Problema, p.Hoy, p.Normal, p.ParaDecidir)).ToList(),
            Comparar(c, comparar));
    }

    private ComparacionDto Comparar(Contexto c, string contra)
    {
        var h = c.Hechos;
        IReadOnlyList<Turno> turnos = contra switch
        {
            "semana" => [Turnos.De(c.Turno.Dia.AddDays(-7), c.Turno.Id)],
            "mes" => ConDatos(Turnos.AnterioresIguales(c.Turno, 26), h).ToList(),
            "anio" => [Turnos.De(c.Turno.Dia.AddYears(-1), c.Turno.Id)],
            _ => c.Referencia.Take(1).ToList(),
        };
        turnos = ConDatos(turnos, h).ToList();

        (double Notificados, double PorCien, double? Cola, double Llamados, string? Comun) Medir(Turno t, DateTimeOffset hasta)
        {
            var certs = h.CertsEn(t.Inicio, hasta).ToList();
            var cola = certs.Where(x => x.Pesd is not null && x.Madc is not null).Select(x => ((x.Ficha is { } f && f < x.Madc ? f : x.Madc!.Value) - x.Pesd!.Value).TotalMinutes).ToList();
            var comun = h.DefectosEn(t.Inicio, hasta).GroupBy(d => d.H.Problema).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            return (certs.Count, certs.Count == 0 ? 0 : 100.0 * certs.Count(x => x.ConDefectos) / certs.Count, cola.Count == 0 ? null : cola.Average(), h.LlamadosEn(t.Inicio, hasta), comun);
        }

        var hoy = Medir(c.Turno, c.Hasta);
        static string? Num(double? v, int decimales = 0) => v is { } x ? Math.Round(x, decimales).ToString(CultureInfo.InvariantCulture) : null;
        if (turnos.Count == 0)
            return new ComparacionDto(contra, true,
            [
                new(FilaComparacion.Notificados, Num(hoy.Notificados), null, null),
                new(FilaComparacion.PorCien, Num(hoy.PorCien), null, null),
                new(FilaComparacion.ColaMadc, Num(hoy.Cola), null, null),
                new(FilaComparacion.Llamados, Num(hoy.Llamados), null, null),
                new(FilaComparacion.DefectoComun, hoy.Comun, null, null),
            ]);

        var antes = turnos.Select(t => Medir(t, c.HastaEn(t))).ToList();
        var notif = antes.Average(a => a.Notificados);
        var porCien = antes.Average(a => a.PorCien);
        var colas = antes.Where(a => a.Cola is not null).Select(a => a.Cola!.Value).ToList();
        double? cola = colas.Count == 0 ? null : colas.Average();
        var llam = antes.Average(a => a.Llamados);
        var comun = antes.Where(a => a.Comun is not null).GroupBy(a => a.Comun).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

        static bool? Mejor(double hoy, double antes, bool masEsMejor, double tolerancia) =>
            Math.Abs(hoy - antes) <= tolerancia ? null : masEsMejor ? hoy > antes : hoy < antes;

        return new ComparacionDto(contra, false,
        [
            new(FilaComparacion.Notificados, Num(hoy.Notificados), Num(notif), Mejor(hoy.Notificados, notif, true, 1)),
            new(FilaComparacion.PorCien, Num(hoy.PorCien), Num(porCien), Mejor(hoy.PorCien, porCien, false, 2)),
            new(FilaComparacion.ColaMadc, Num(hoy.Cola), Num(cola), hoy.Cola is { } qq && cola is { } kk ? Mejor(qq, kk, false, 3) : null),
            new(FilaComparacion.Llamados, Num(hoy.Llamados), Num(llam, 1), Mejor(hoy.Llamados, llam, false, 0.5)),
            new(FilaComparacion.DefectoComun, hoy.Comun, comun, null),
        ]);
    }
}
