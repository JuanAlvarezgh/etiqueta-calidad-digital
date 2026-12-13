using Etiqueta.Api.Carros;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Tarjetas;

// Cabina: el carro que el dispositivo creía leer. Solo cuenta en lo que llega tarde desde la cola.
public sealed record PeticionLectura(Guid EventoId, string? UidNfc = null, DateTimeOffset? HoraDispositivo = null, string? Cabina = null);
public sealed record PeticionTarjeta(Guid EventoId, DateTimeOffset? HoraDispositivo = null);
// Sin cabina, el sistema elige el siguiente carro del secuencial de la fecha (hoy si no se indica).
// Con cabina, la persona eligió el carro (modo manual: reprocesos, carros fuera de orden).
public sealed record PeticionAsignar(Guid EventoId, string? Cabina = null, DateOnly? Fecha = null);
public sealed record PeticionReemplazo(Guid EventoId, string Nueva);

public sealed record TarjetaDto(string Numero, EstadoTarjeta Estado, string? Cabina, DateTimeOffset? UltimaLectura, BaseLinea? BaseActual);
public sealed record AsignacionDto(string Tarjeta, string Cabina, string Modelo, string Color, int Secuencia, LoteDto? Lote, DateTimeOffset Hora, string Por);
public enum EstadoEnSecuencial { Pendiente, Asignado, SalioDeSoldadura }
public sealed record CarroSecuenciaDto(string Cabina, string Modelo, string Color, int Secuencia, string? Tarjeta, LoteDto? Lote,
    EstadoEnSecuencial Estado, UbicacionCarro Ubicacion, DateTimeOffset? AsignadaEn, string? AsignadaPor);
public sealed record TarjetaPerdidaDto(string Numero, string? Cabina, DateTimeOffset? UltimaLectura);
// El secuencial completo de un día: lo asignado no desaparece de la lista aunque el carro avance.
public sealed record SecuenciaDto(
    DateOnly Fecha, bool HaySecuencial, IReadOnlyList<CarroSecuenciaDto> Carros, int Asignados, int Total,
    int TarjetasLibres, int Danadas, IReadOnlyList<TarjetaPerdidaDto> Perdidas, string? UnaLibre);

public static class EndpointsTarjetas
{
    public static void MapearTarjetas(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/tarjetas").WithTags("tarjetas");

        g.MapGet("/{numero}", async (string numero, ContextoEtiqueta db) =>
            {
                var t = await db.Tarjetas.AsNoTracking().FirstOrDefaultAsync(t => t.Numero == numero);
                if (t is null) return NoRegistrada(numero);
                var ubicacion = t.CabinaActual is null ? (UbicacionCarro?)null : await db.Carros.AsNoTracking()
                    .Where(c => c.Cabina == t.CabinaActual).Select(c => (UbicacionCarro?)c.Ubicacion).FirstOrDefaultAsync();
                return Results.Ok(new TarjetaDto(t.Numero, t.Estado, t.CabinaActual, t.UltimaLectura,
                    ubicacion is { } u ? Ubicaciones.BaseDe(u) : null));
            })
            .WithName("Tarjeta").Produces<TarjetaDto>().Para([.. Roles.Linea, Rol.Garantia]);

        // Escanear la tarjeta del carro (QR, NFC o lector USB). Deja constancia de quién la leyó:
        // de eso depende que el recuperador pueda sellar y que el carro avance de base.
        g.MapPost("/{numero}/lectura", async (string numero, PeticionLectura p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var t = await db.Tarjetas.FirstOrDefaultAsync(x => x.Numero == numero);
                if (t is null) return NoRegistrada(numero);
                var diferida = Ejecutor.EsDiferido(http) && p.Cabina is not null;
                // Reenvío de la cola que ya se aplicó: se contesta con el carro de entonces, aunque la tarjeta haya cambiado.
                if (diferida && await ej.YaAplicadoAsync(p.EventoId))
                    return await ej.SobreCarroAsync(http, p.Cabina!, p.EventoId, "lectura", null, null, (_, _, _) => Task.CompletedTask);
                if (t.UidNfc is not null && p.UidNfc is not null && !string.Equals(t.UidNfc, p.UidNfc, StringComparison.OrdinalIgnoreCase))
                    throw new ReglaDeNegocioException("tarjeta.chipNoCorresponde", $"El chip no corresponde a la tarjeta {numero}. Puede ser una copia: avise al supervisor.", new { numero });
                switch (t.Estado)
                {
                    case EstadoTarjeta.Libre: throw new ReglaDeNegocioException("tarjeta.sinCarro", $"La tarjeta {numero} no tiene carro. Devuélvala a base rodante.", new { numero });
                    case EstadoTarjeta.Danada: throw new ReglaDeNegocioException("tarjeta.danada", $"La tarjeta {numero} está dañada. Llévela a base rodante.", new { numero });
                    case EstadoTarjeta.Perdida: throw new ReglaDeNegocioException("tarjeta.perdida", $"La tarjeta {numero} figura como perdida. Llévela al supervisor.", new { numero });
                }
                // Mientras el dispositivo estaba sin red la tarjeta pudo liberarse y pasar a otro carro:
                // el escaneo de entonces no puede caer en el carro de ahora.
                if (diferida && p.Cabina != t.CabinaActual)
                    throw new ReglaDeNegocioException("tarjeta.otroCarro", $"La tarjeta {numero} ya está en la cabina {t.CabinaActual}. El escaneo guardado sin red era de la cabina {p.Cabina} y no se aplica.",
                        new { numero, cabina = t.CabinaActual, cabinaVieja = p.Cabina });
                return await ej.SobreCarroAsync(http, t.CabinaActual!, p.EventoId, "lectura", new { tarjeta = numero }, p.HoraDispositivo,
                    (carro, quien, hora) =>
                    {
                        carro.Escanear(quien, hora);
                        t.RegistrarLectura(hora);
                        return Task.CompletedTask;
                    });
            })
            .WithName("LeerTarjeta").Produces<CarroDto>().Para(Roles.Linea);

        // Base rodante: la tarjeta libre se asigna al siguiente carro del secuencial del día, o al carro que la persona eligió.
        g.MapPost("/{numero}/asignar", async (string numero, PeticionAsignar p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                if (await ej.YaAplicadoAsync(p.EventoId)) return await UltimaAsignacion(numero, db, http);

                var t = await db.Tarjetas.FirstOrDefaultAsync(x => x.Numero == numero);
                if (t is null) return NoRegistrada(numero);
                t.ExigirLibre();

                Carro? carro;
                if (!string.IsNullOrWhiteSpace(p.Cabina))
                {
                    var cabina = p.Cabina.Trim();
                    carro = await db.Carros.FirstOrDefaultAsync(c => c.Cabina == cabina);
                    if (carro is null) return Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina });
                    if (carro.Ubicacion != UbicacionCarro.BaseRodante || carro.VoBoDe(Recuadro.Sanop) is not null)
                        throw new ReglaDeNegocioException("tarjeta.carroYaPaso", $"La cabina {cabina} ya pasó por base rodante.", new { cabina });
                }
                else
                {
                    var fecha = p.Fecha ?? ej.HoyEnPlanta();
                    carro = await PorAsignar(db, fecha).OrderBy(c => c.Secuencia).FirstOrDefaultAsync();
                    if (carro is null && !await db.Carros.AnyAsync(c => c.FechaProgramada == fecha))
                        // Sin secuencial cargado para la fecha: los carros sueltos de base rodante, como antes.
                        carro = await db.Carros
                            .Where(c => c.FechaProgramada == null && c.TarjetaActual == null && c.Certificacion == null && c.Ubicacion == UbicacionCarro.BaseRodante)
                            .OrderBy(c => c.Secuencia).FirstOrDefaultAsync()
                            ?? throw new ReglaDeNegocioException("tarjeta.sinSecuencial", $"No hay secuencial cargado para el {fecha:dd/MM/yyyy}.", new { fecha = fecha.ToString("yyyy-MM-dd") });
                    if (carro is null)
                        throw new ReglaDeNegocioException("tarjeta.secuencialCompleto", $"Ya se asignaron todos los carros del secuencial del {fecha:dd/MM/yyyy}.", new { fecha = fecha.ToString("yyyy-MM-dd") });
                }

                var ahora = ej.Ahora();
                var quien = http.User.Usuario();
                carro.AsignarTarjeta(numero, quien, ahora);
                t.Asignar(carro.Cabina, ahora);

                if (!await ej.GuardarAsync(p.EventoId, "asignacion", carro.Cabina, BaseLinea.Soldadura, new { tarjeta = numero, manual = !string.IsNullOrWhiteSpace(p.Cabina) }, null, http))
                    return await UltimaAsignacion(numero, db, http);
                return Results.Ok(new AsignacionDto(numero, carro.Cabina, carro.Modelo, carro.Color, carro.Secuencia, Dtos.Lote(carro), ahora, quien.Nombre));
            })
            .WithName("AsignarTarjeta").Produces<AsignacionDto>().Para(Rol.Preparador, Rol.Supervisor);

        g.MapPost("/{numero}/reemplazar", async (string numero, PeticionReemplazo p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var vieja = await db.Tarjetas.FirstOrDefaultAsync(x => x.Numero == numero);
                var nueva = await db.Tarjetas.FirstOrDefaultAsync(x => x.Numero == p.Nueva);
                if (vieja is null) return NoRegistrada(numero);
                if (nueva is null) return NoRegistrada(p.Nueva);
                if (vieja.CabinaActual is null) throw new ReglaDeNegocioException("tarjeta.sinCarroQueReemplazar", $"La tarjeta {numero} no tiene carro que reemplazar.", new { numero });
                return await ej.SobreCarroAsync(http, vieja.CabinaActual, p.EventoId, "reemplazo", new { vieja = numero, nueva = p.Nueva }, null,
                    (carro, quien, hora) =>
                    {
                        Tarjeta.Reemplazar(vieja, nueva, hora);
                        carro.ReemplazarTarjeta(nueva.Numero, quien, hora);
                        return Task.CompletedTask;
                    });
            })
            .WithName("ReemplazarTarjeta").Produces<CarroDto>().Para(Rol.Supervisor);

        g.MapPost("/{numero}/danada", async (string numero, PeticionTarjeta p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var t = await db.Tarjetas.FirstOrDefaultAsync(x => x.Numero == numero);
                if (t is null) return NoRegistrada(numero);
                if (await ej.YaAplicadoAsync(p.EventoId)) return Results.Ok(new TarjetaDto(t.Numero, t.Estado, t.CabinaActual, t.UltimaLectura, null));
                t.MarcarDanada(ej.Ahora());
                await ej.GuardarAsync(p.EventoId, "tarjeta-danada", null, null, new { tarjeta = numero }, p.HoraDispositivo, http);
                return Results.Ok(new TarjetaDto(t.Numero, t.Estado, t.CabinaActual, t.UltimaLectura, null));
            })
            .WithName("MarcarTarjetaDanada").Produces<TarjetaDto>().Para(Rol.Preparador, Rol.Supervisor);

        rutas.MapGet("/secuencia/turno", async (DateOnly? fecha, ContextoEtiqueta db, Ejecutor ej) =>
            {
                var dia = fecha ?? ej.HoyEnPlanta();
                var haySecuencial = await db.Carros.AnyAsync(c => c.FechaProgramada == dia);
                // Sin secuencial para el día: los carros sueltos que siguen en base rodante.
                var q = haySecuencial
                    ? db.Carros.AsNoTracking().Where(c => c.FechaProgramada == dia)
                    : db.Carros.AsNoTracking().Where(c => c.FechaProgramada == null && c.Ubicacion == UbicacionCarro.BaseRodante && c.Certificacion == null);
                var filas = await q.OrderBy(c => c.Secuencia).Take(400)
                    .Select(c => new
                    {
                        c.Cabina, c.Modelo, c.Color, c.Secuencia, c.TarjetaActual, c.Ubicacion,
                        Lote = c.FechaProgramada == null ? null : new LoteDto(c.FechaProgramada.Value, c.TurnoProgramado!, c.Prefijo!, c.Lote!,
                            c.PosicionLote!.Value, c.CantidadLote!.Value, c.Destino!, c.VersionComercial!),
                        Sanop = c.VoBos.Where(v => v.Recuadro == Recuadro.Sanop).Select(v => new { v.Hora, v.NombreUsuario }).FirstOrDefault(),
                    })
                    .ToListAsync();

                // La tarjeta de un carro ya certificado volvió al buzón: se busca en su historia.
                var salieron = filas.Where(f => f.TarjetaActual == null && f.Sanop != null).Select(f => f.Cabina).ToList();
                var anteriores = salieron.Count == 0 ? [] : await db.Tarjetas.AsNoTracking()
                    .SelectMany(t => t.Asignaciones.Where(a => salieron.Contains(a.Cabina)), (t, a) => new { t.Numero, a.Cabina, a.Desde })
                    .ToListAsync();
                var primera = anteriores.GroupBy(a => a.Cabina).ToDictionary(g => g.Key, g => g.OrderBy(a => a.Desde).First().Numero);

                var carros = filas.Select(f => new CarroSecuenciaDto(f.Cabina, f.Modelo, f.Color, f.Secuencia,
                    f.TarjetaActual ?? primera.GetValueOrDefault(f.Cabina), f.Lote,
                    f.Sanop is null ? EstadoEnSecuencial.Pendiente : f.Ubicacion >= UbicacionCarro.StockPintura ? EstadoEnSecuencial.SalioDeSoldadura : EstadoEnSecuencial.Asignado,
                    f.Ubicacion, f.Sanop?.Hora, f.Sanop?.NombreUsuario)).ToList();

                var perdidas = await db.Tarjetas.AsNoTracking().Where(t => t.Estado == EstadoTarjeta.Perdida)
                    .OrderBy(t => t.UltimaLectura).Take(20)
                    .Select(t => new TarjetaPerdidaDto(t.Numero, t.CabinaActual, t.UltimaLectura)).ToListAsync();
                // Una del buzón para quien no tiene la caja a mano (el recorrido de prueba la sugiere). Las impresas quedan para la demo en físico.
                var unaLibre = await db.Tarjetas.AsNoTracking()
                    .Where(t => t.Estado == EstadoTarjeta.Libre && !t.Numero.StartsWith("T-09"))
                    .OrderBy(t => t.Numero).Select(t => t.Numero).FirstOrDefaultAsync();
                return Results.Ok(new SecuenciaDto(
                    dia, haySecuencial, carros, carros.Count(c => c.Estado != EstadoEnSecuencial.Pendiente), carros.Count,
                    await db.Tarjetas.CountAsync(t => t.Estado == EstadoTarjeta.Libre),
                    await db.Tarjetas.CountAsync(t => t.Estado == EstadoTarjeta.Danada),
                    perdidas,
                    unaLibre));
            })
            .WithName("SecuenciaDelTurno").WithTags("tarjetas").Produces<SecuenciaDto>().Para(Rol.Preparador, Rol.Supervisor);
    }

    // Carros del secuencial de la fecha que todavía no pasan por base rodante.
    private static IQueryable<Carro> PorAsignar(ContextoEtiqueta db, DateOnly fecha) =>
        db.Carros.Where(c => c.FechaProgramada == fecha && c.TarjetaActual == null && c.Certificacion == null
            && c.Ubicacion == UbicacionCarro.BaseRodante && !c.VoBos.Any(v => v.Recuadro == Recuadro.Sanop));

    private static IResult NoRegistrada(string numero) => Problema.Con(404, "tarjeta.noRegistrada", $"La tarjeta {numero} no está registrada.", new { numero });

    private static async Task<IResult> UltimaAsignacion(string numero, ContextoEtiqueta db, HttpContext http)
    {
        http.Response.Headers[Ejecutor.CabeceraDuplicado] = "1";
        var c = await db.Carros.AsNoTracking().FirstOrDefaultAsync(x => x.TarjetaActual == numero);
        return c is null
            ? Problema.Con(409, "tarjeta.noAsignada", $"La tarjeta {numero} no está asignada.", new { numero })
            : Results.Ok(new AsignacionDto(numero, c.Cabina, c.Modelo, c.Color, c.Secuencia, Dtos.Lote(c),
                c.VoBoDe(Recuadro.Sanop)?.Hora ?? DateTimeOffset.MinValue, c.VoBoDe(Recuadro.Sanop)?.NombreUsuario ?? ""));
    }
}
