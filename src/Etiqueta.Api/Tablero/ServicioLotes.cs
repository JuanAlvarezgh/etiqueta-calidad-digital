using Etiqueta.Api.Carros;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Etiqueta.Api.Tablero;

// «Con qué se compara»: carros de la misma versión y destino; si son pocos, de la misma versión; si no, del mismo modelo.
public enum Comparado { VersionYDestino, Version, Modelo, Planta }
public enum NivelRiesgo { Bajo, Normal, Alto, SinDatos }
// Porcentaje: de los carros iguales que tuvieron el problema. PorcentajePlanta: lo mismo en toda la planta.
// Propio: a estos carros les pasa claramente más que al resto (ver ServicioLotes.EsPropio).
public sealed record ProblemaFrecuenteDto(BaseLinea Base, string Problema, string Donde, double Porcentaje, int Carros, double PorcentajePlanta, bool Propio);
public sealed record PerfilDto(Comparado Comparado, int Carros, double PorcentajeConDefectos, double PorcentajePlanta, NivelRiesgo Nivel,
    IReadOnlyList<ProblemaFrecuenteDto> Problemas);
public sealed record LoteRiesgoDto(string Turno, string Prefijo, string Lote, string Version, string Destino, string Modelo, int Cantidad,
    int Asignados, int Certificados, int PrimeraSecuencia, PerfilDto Perfil);
public sealed record LotesDelDiaDto(DateOnly Fecha, int DiasDeHistoria, IReadOnlyList<LoteRiesgoDto> Lotes, bool Sinteticos);

public sealed record ConteoBaseDto(BaseLinea Base, int Cantidad);
public sealed record ProblemaTurnoDto(BaseLinea Base, string Problema, string Donde, int Cantidad);
public sealed record ResumenTurnoDto(
    DateOnly Dia, string Turno, DateTimeOffset Inicio, DateTimeOffset Fin, bool EnCurso,
    int Planeados, int Asignados, int Certificados, int CertificadosSinDefectos,
    int Defectos, IReadOnlyList<ConteoBaseDto> PorBase, IReadOnlyList<ProblemaTurnoDto> Repetidos,
    double? MinutosRecuperacion, double? MinutosValidacion, IReadOnlyList<ConteoBaseDto> PendientesAlCierre,
    int NokControles, int Llamados, int LlamadosAtendidos, double? MinutosEsperaLlamado,
    int TarjetasLibres, int PosiblesPerdidas, bool Sinteticos);

// Predicción por lote y resumen del turno. Sin IA: conteos sobre la historia de la planta.
// Como el resto del tablero, nunca hay datos por persona.
public sealed class ServicioLotes(ContextoEtiqueta db, TimeProvider reloj, IMemoryCache cache, IConfiguration configuracion)
{
    public const int DiasDeHistoria = 30;
    private const int MinimoParaComparar = 20;
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");

    private sealed record DefectoHecho(BaseLinea Base, string Problema, string Donde);
    private sealed record CarroHecho(string Modelo, string? Version, string? Destino, DefectoHecho[] Defectos);

    private bool Sinteticos => configuracion.GetValue("Tablero:DatosSinteticos", true);

    private DateOnly Hoy() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Bogota).DateTime);

    // Carros certificados en los últimos 30 días con sus defectos (sin los anulados). Se guarda 10 minutos.
    private async Task<List<CarroHecho>> HistoriaAsync()
    {
        var hasta = reloj.GetUtcNow();
        var desde = hasta.AddDays(-DiasDeHistoria);
        return (await cache.GetOrCreateAsync($"lotes:historia:{desde:yyyyMMddHH}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var filas = await db.Carros.AsNoTracking()
                .Where(c => c.Certificacion != null && c.Certificacion.Hora >= desde && c.Certificacion.Hora <= hasta)
                .Select(c => new
                {
                    c.Modelo, c.VersionComercial, c.Destino,
                    Defectos = c.Defectos.Where(d => d.Estado != EstadoDefecto.Anulado)
                        .Select(d => new { d.Base, d.Problema, d.Ubicacion.Pieza, d.Ubicacion.Sistema }).ToList(),
                })
                .ToListAsync();
            return filas.Select(f => new CarroHecho(f.Modelo, f.VersionComercial, f.Destino,
                [.. f.Defectos.Select(d => new DefectoHecho(d.Base, d.Problema, d.Pieza ?? d.Sistema ?? ""))])).ToList();
        }))!;
    }

    private static PerfilDto Perfil(List<CarroHecho> historia, string modelo, string? version, string? destino)
    {
        var mismaVersionDestino = historia.Where(c => version != null && c.Version == version && c.Destino == destino).ToList();
        var mismaVersion = historia.Where(c => version != null && c.Version == version).ToList();
        var mismoModelo = historia.Where(c => c.Modelo == modelo).ToList();
        var (comparado, grupo) = mismaVersionDestino.Count >= MinimoParaComparar ? (Comparado.VersionYDestino, mismaVersionDestino)
            : mismaVersion.Count >= MinimoParaComparar ? (Comparado.Version, mismaVersion)
            : mismoModelo.Count >= MinimoParaComparar ? (Comparado.Modelo, mismoModelo)
            : (Comparado.Planta, historia);

        double Porcentaje(int n, int total) => total == 0 ? 0 : Math.Round(100.0 * n / total, 1);
        var conDefectosPlanta = historia.Count(c => c.Defectos.Length > 0);
        var conDefectos = grupo.Count(c => c.Defectos.Length > 0);
        var planta = Porcentaje(conDefectosPlanta, historia.Count);
        var propio = Porcentaje(conDefectos, grupo.Count);

        // Un problema cuenta una vez por carro, aunque el carro lo tenga dos veces.
        var enPlanta = historia.SelectMany(c => c.Defectos.Distinct()).GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());
        var todos = grupo.SelectMany(c => c.Defectos.Distinct())
            .GroupBy(d => d)
            .Select(g =>
            {
                var tasaPlanta = enPlanta.GetValueOrDefault(g.Key) / (double)historia.Count;
                return new ProblemaFrecuenteDto(g.Key.Base, g.Key.Problema, g.Key.Donde, Porcentaje(g.Count(), grupo.Count), g.Count(),
                    Porcentaje(enPlanta.GetValueOrDefault(g.Key), historia.Count), comparado != Comparado.Planta && EsPropio(g.Count(), grupo.Count, tasaPlanta));
            })
            .ToList();
        // Primero lo que distingue a estos carros del resto de la planta; después, lo más frecuente.
        var problemas = todos.Where(p => p.Propio).OrderByDescending(p => p.Porcentaje - p.PorcentajePlanta)
            .Concat(todos.Where(p => !p.Propio).OrderByDescending(p => p.Carros).ThenBy(p => p.Problema, StringComparer.Ordinal))
            .Take(3).ToList();

        // Riesgo alto: estos carros tienen un problema propio, o fallan en general más que la planta (1,25 veces y más de dos
        // desviaciones por encima de lo esperado). Bajo: fallan claramente menos. Comparar la planta consigo misma no dice nada.
        var esperado = grupo.Count * (historia.Count == 0 ? 0 : conDefectosPlanta / (double)historia.Count);
        var desviacion = Math.Sqrt(esperado);
        var nivel = comparado == Comparado.Planta || grupo.Count < MinimoParaComparar || planta == 0 ? NivelRiesgo.SinDatos
            : problemas.Any(p => p.Propio) || (propio >= planta * 1.25 && conDefectos > esperado + 2 * desviacion) ? NivelRiesgo.Alto
            : propio <= planta * 0.8 && conDefectos < esperado - 2 * desviacion ? NivelRiesgo.Bajo
            : NivelRiesgo.Normal;
        return new PerfilDto(comparado, grupo.Count, propio, planta, nivel, problemas);
    }

    // Un problema es propio de estos carros si les pasa al menos el doble que al resto y no es casualidad: con la tasa
    // de la planta se esperarían e casos; hace falta pasar de e + 3·√e (tres desviaciones de Poisson) y tener 5 carros o más.
    // Se piden tres desviaciones porque cada lote se compara en decenas de problemas a la vez.
    public static bool EsPropio(int casos, int carros, double tasaPlanta)
    {
        var e = carros * tasaPlanta;
        return casos >= 5 && casos >= 2 * e && casos > e + 3 * Math.Sqrt(e);
    }

    // Qué suele fallar en carros como este: lo ven el inspector y el operario al abrir el carro.
    public async Task<PerfilDto?> PerfilDeCarroAsync(string cabina)
    {
        var c = await db.Carros.AsNoTracking().Where(x => x.Cabina == cabina)
            .Select(x => new { x.Modelo, x.VersionComercial, x.Destino }).FirstOrDefaultAsync();
        return c is null ? null : Perfil(await HistoriaAsync(), c.Modelo, c.VersionComercial, c.Destino);
    }

    public async Task<LotesDelDiaDto> LotesAsync(DateOnly? fecha)
    {
        var dia = fecha ?? Hoy();
        var carros = await db.Carros.AsNoTracking().Where(c => c.FechaProgramada == dia)
            .Select(c => new
            {
                c.TurnoProgramado, c.Prefijo, c.Lote, c.VersionComercial, c.Destino, c.Modelo, c.CantidadLote, c.Secuencia,
                Asignado = c.VoBos.Any(v => v.Recuadro == Recuadro.Sanop),
                Certificado = c.Certificacion != null,
            })
            .ToListAsync();
        var historia = await HistoriaAsync();
        var lotes = carros.GroupBy(c => (c.Prefijo, c.Lote))
            .Select(l =>
            {
                var x = l.First();
                return new LoteRiesgoDto(x.TurnoProgramado!, l.Key.Prefijo!, l.Key.Lote!, x.VersionComercial!, x.Destino!, x.Modelo,
                    x.CantidadLote ?? l.Count(), l.Count(c => c.Asignado), l.Count(c => c.Certificado), l.Min(c => c.Secuencia),
                    Perfil(historia, x.Modelo, x.VersionComercial, x.Destino));
            })
            .OrderBy(l => l.PrimeraSecuencia).ToList();
        return new LotesDelDiaDto(dia, DiasDeHistoria, lotes, Sinteticos);
    }

    // ---------------------------------------------------------------- Resumen del turno

    public async Task<ResumenTurnoDto> ResumenAsync(DateOnly? fecha, string? turnoId)
    {
        var ahora = reloj.GetUtcNow();
        var turno = fecha is { } f ? Turnos.De(f, turnoId == "B" ? "B" : "A") : Turnos.ActualOUltimo(ahora);
        var desde = turno.Inicio;
        var hasta = ahora < turno.Fin ? ahora : turno.Fin;
        var enCurso = ahora >= turno.Inicio && ahora < turno.Fin;

        var planeados = await db.Carros.CountAsync(c => c.FechaProgramada == turno.Dia && c.TurnoProgramado == turno.Id);
        var asignados = await db.Carros.CountAsync(c => c.VoBos.Any(v => v.Recuadro == Recuadro.Sanop && v.Hora >= desde && v.Hora < hasta));
        var certs = await db.Carros.AsNoTracking()
            .Where(c => c.Certificacion != null && c.Certificacion.Hora >= desde && c.Certificacion.Hora < hasta)
            .Select(c => c.Defectos.Any(d => d.Estado != EstadoDefecto.Anulado)).ToListAsync();

        var defectos = await db.Defectos.AsNoTracking()
            .Where(d => d.CreadoEn >= desde && d.CreadoEn < hasta && d.Estado != EstadoDefecto.Anulado)
            .Select(d => new { d.Base, d.Problema, Donde = d.Ubicacion.Pieza ?? d.Ubicacion.Sistema ?? "" }).ToListAsync();
        var recuperados = await db.Defectos.AsNoTracking()
            .Where(d => d.HoraRecuperacion >= desde && d.HoraRecuperacion < hasta)
            .Select(d => new { d.CreadoEn, Hora = d.HoraRecuperacion!.Value }).ToListAsync();
        var validados = await db.Defectos.AsNoTracking()
            .SelectMany(d => d.Historial.Where(m => m.Accion == AccionDefecto.Validado && m.Hora >= desde && m.Hora < hasta),
                (d, m) => new { m.Hora, d.HoraRecuperacion }).ToListAsync();

        // Abiertos al cierre: nacidos antes del corte y sin validar, anular ni descartar antes de ese momento.
        // (Un defecto que se reabre después de validado cuenta como cerrado: es raro y lo ve el supervisor aparte.)
        AccionDefecto[] cierres = [AccionDefecto.Validado, AccionDefecto.Anulado, AccionDefecto.Descartado];
        var limite = hasta.AddDays(-15);
        var pendientes = await db.Defectos.AsNoTracking()
            .Where(d => d.CreadoEn < hasta && d.CreadoEn >= limite && !d.Historial.Any(m => cierres.Contains(m.Accion) && m.Hora < hasta))
            .GroupBy(d => d.Base).Select(g => new ConteoBaseDto(g.Key, g.Count())).ToListAsync();

        Recuadro[] controles = [.. Recuadros.ControlesFinales];
        var nok = await db.Carros.AsNoTracking()
            .SelectMany(c => c.VoBos.Where(v => v.Resultado == Resultado.Nok && v.Hora >= desde && v.Hora < hasta && controles.Contains(v.Recuadro)))
            .CountAsync();
        var llamados = await db.Llamados.AsNoTracking().Where(l => l.Hora >= desde && l.Hora < hasta)
            .Select(l => new { l.Hora, l.HoraAtencion }).ToListAsync();

        static double? Mediana(IEnumerable<double> valores)
        {
            var v = valores.Where(x => x >= 0).OrderBy(x => x).ToList();
            if (v.Count == 0) return null;
            var m = v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
            return Math.Round(m, 1);
        }

        var atendidos = llamados.Where(l => l.HoraAtencion != null).ToList();
        return new ResumenTurnoDto(
            turno.Dia, turno.Id, turno.Inicio, turno.Fin, enCurso,
            planeados, asignados, certs.Count, certs.Count(conDefectos => !conDefectos),
            defectos.Count,
            [.. defectos.GroupBy(d => d.Base).Select(g => new ConteoBaseDto(g.Key, g.Count())).OrderBy(b => b.Base)],
            [.. defectos.GroupBy(d => (d.Base, d.Problema, d.Donde)).Select(g => new ProblemaTurnoDto(g.Key.Base, g.Key.Problema, g.Key.Donde, g.Count()))
                .OrderByDescending(p => p.Cantidad).ThenBy(p => p.Problema, StringComparer.Ordinal).Take(3)],
            Mediana(recuperados.Select(r => (r.Hora - r.CreadoEn).TotalMinutes)),
            Mediana(validados.Where(v => v.HoraRecuperacion != null).Select(v => (v.Hora - v.HoraRecuperacion!.Value).TotalMinutes)),
            [.. pendientes.OrderBy(b => b.Base)],
            nok, llamados.Count, atendidos.Count,
            atendidos.Count == 0 ? null : Math.Round(atendidos.Average(l => (l.HoraAtencion!.Value - l.Hora).TotalMinutes), 1),
            await db.Tarjetas.CountAsync(t => t.Estado == EstadoTarjeta.Libre),
            await db.Tarjetas.CountAsync(t => t.Estado == EstadoTarjeta.Perdida),
            Sinteticos);
    }
}
