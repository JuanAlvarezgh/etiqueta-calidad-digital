using System.Security.Claims;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Linea;

public sealed record CarroEnColaDto(string Cabina, string Modelo, string Color, int Secuencia, int Pendientes, IReadOnlyList<string> Problemas);
public sealed record PorValidarDto(Guid DefectoId, string Cabina, BaseLinea Base, string Donde, string Problema, string? Sello, DateTimeOffset? Hora);
public sealed record LlamadoDto(Guid Id, BaseLinea Base, string Puesto, string? Cabina, string Texto, EstadoLlamado Estado,
    string Creador, DateTimeOffset Hora, string? Atendio, DateTimeOffset? HoraAtencion);
public sealed record PeticionLlamado(Guid EventoId, string? Cabina, string Texto, DateTimeOffset? HoraDispositivo = null);
public sealed record PeticionAtender(Guid EventoId, DateTimeOffset? HoraDispositivo = null);

public static class EndpointsLinea
{
    public static void MapearLinea(this IEndpointRouteBuilder rutas)
    {
        var colas = rutas.MapGroup("/colas").WithTags("colas");

        // Cola del recuperador: carros de su base con pendientes, de cualquier base,
        // en el orden en que salen de la base (el primero de la secuencia sale antes).
        colas.MapGet("/recuperacion", async ([FromQuery(Name = "base")] BaseLinea? baseLinea, ClaimsPrincipal yo, ContextoEtiqueta db) =>
            {
                var b = baseLinea ?? yo.Usuario().Base;
                if (b is null) return Problema.Con(400, "comun.indiqueBase", "Indique la base.");
                var enLaBase = EndpointsCarros.UbicacionesDe(b.Value);
                var filas = await db.Carros.AsNoTracking()
                    .Where(c => c.Certificacion == null && enLaBase.Contains(c.Ubicacion) && c.Defectos.Any(d => d.Estado == EstadoDefecto.Pendiente))
                    .OrderBy(c => c.Secuencia)
                    .Select(c => new
                    {
                        c.Cabina, c.Modelo, c.Color, c.Secuencia,
                        Problemas = c.Defectos.Where(d => d.Estado == EstadoDefecto.Pendiente).OrderBy(d => d.CreadoEn).Select(d => d.Problema).ToList(),
                    })
                    .ToListAsync();
                return Results.Ok(filas.Select(f => new CarroEnColaDto(f.Cabina, f.Modelo, f.Color, f.Secuencia, f.Problemas.Count, f.Problemas)).ToList());
            })
            .WithName("ColaRecuperacion").Produces<List<CarroEnColaDto>>().Para(Rol.Recuperador, Rol.Supervisor);

        // Lo que espera el sello cuadrado del inspector: recuperaciones de carros que están en su base.
        colas.MapGet("/validacion", async ([FromQuery(Name = "base")] BaseLinea? baseLinea, ClaimsPrincipal yo, ContextoEtiqueta db) =>
            {
                var b = baseLinea ?? yo.Usuario().Base;
                if (b is null) return Problema.Con(400, "comun.indiqueBase", "Indique la base.");
                var enLaBase = EndpointsCarros.UbicacionesDe(b.Value);
                var filas = await db.Carros.AsNoTracking()
                    .Where(c => c.Certificacion == null && enLaBase.Contains(c.Ubicacion))
                    .SelectMany(c => c.Defectos.Where(d => d.Estado == EstadoDefecto.Recuperado), (c, d) => new { c.Cabina, c.Secuencia, Defecto = d })
                    .OrderBy(x => x.Defecto.HoraRecuperacion)
                    .ToListAsync();
                return Results.Ok(filas.Select(x => new PorValidarDto(x.Defecto.Id, x.Cabina, x.Defecto.Base, x.Defecto.Ubicacion.ToString(),
                    x.Defecto.Problema, x.Defecto.SelloRecuperacion, x.Defecto.HoraRecuperacion)).ToList());
            })
            .WithName("ColaValidacion").Produces<List<PorValidarDto>>().Para(Rol.Inspector, Rol.Supervisor);

        var llamados = rutas.MapGroup("/llamados").WithTags("llamados");

        llamados.MapGet("", async ([FromQuery(Name = "base")] BaseLinea? baseLinea, bool? abiertos, ClaimsPrincipal yo, ContextoEtiqueta db) =>
            {
                var quien = yo.Usuario();
                var b = baseLinea ?? (quien.Rol == Rol.Inspector ? quien.Base : null);
                var q = db.Llamados.AsNoTracking().AsQueryable();
                if (b is { } x) q = q.Where(l => l.Base == x);
                if (abiertos ?? true) q = q.Where(l => l.Estado == EstadoLlamado.Abierto);
                return Results.Ok(await q.OrderByDescending(l => l.Hora).Take(100).Select(l => Dto(l)).ToListAsync());
            })
            .WithName("Llamados").Produces<List<LlamadoDto>>().Para(Rol.Inspector, Rol.Supervisor);

        // «Mis reportes de hoy» del operario: sus llamados y si ya los atendieron.
        llamados.MapGet("/mios", async (ClaimsPrincipal yo, ContextoEtiqueta db, Ejecutor ej) =>
            {
                var id = yo.Usuario().Id;
                var desde = ej.Ahora().AddHours(-12);
                return Results.Ok(await db.Llamados.AsNoTracking().Where(l => l.CreadoPor == id && l.Hora >= desde)
                    .OrderByDescending(l => l.Hora).Select(l => Dto(l)).ToListAsync());
            })
            .WithName("MisLlamados").Produces<List<LlamadoDto>>().Para(Roles.Linea);

        llamados.MapPost("", async (PeticionLlamado p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                if (await ej.YaAplicadoAsync(p.EventoId) && await db.Llamados.FindAsync(p.EventoId) is { } previo) return Results.Ok(Dto(previo));
                var l = Llamado.Crear(p.EventoId, http.User.Usuario(), string.IsNullOrWhiteSpace(p.Cabina) ? null : p.Cabina, p.Texto, ej.HoraDelHecho(http, p.HoraDispositivo));
                db.Llamados.Add(l);
                if (!await ej.GuardarAsync(p.EventoId, "llamado", l.Cabina, l.Base, new { p.Texto }, p.HoraDispositivo, http))
                    return Results.Ok(Dto((await db.Llamados.FindAsync(p.EventoId))!));
                return Results.Ok(Dto(l));
            })
            .WithName("Llamar").Produces<LlamadoDto>().Para(Rol.Operario, Rol.Inspector, Rol.Recuperador, Rol.ControlFinal);

        llamados.MapPost("/{id:guid}/atender", async (Guid id, PeticionAtender p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var l = await db.Llamados.FindAsync(id);
                if (l is null) return Problema.Con(404, "llamado.noExiste", "Ese llamado no existe.");
                if (await ej.YaAplicadoAsync(p.EventoId)) return Results.Ok(Dto(l));
                // Lo atiende una sola persona: la segunda recibe 409 con quién lo atendió y a qué hora.
                try
                {
                    l.Atender(http.User.Usuario(), ej.HoraDelHecho(http, p.HoraDispositivo));
                    if (!await ej.GuardarAsync(p.EventoId, "llamado-atendido", l.Cabina, l.Base, new { llamado = id }, p.HoraDispositivo, http))
                        return Results.Ok(Dto((await db.Llamados.FindAsync(id))!));
                }
                catch (ReglaDeNegocioException e) when (e.Mensaje.Codigo == "llamado.yaAtendido")
                {
                    return Problema.Con(409, e.Mensaje);
                }
                catch (DbUpdateConcurrencyException)
                {
                    db.ChangeTracker.Clear();
                    var atendido = await db.Llamados.AsNoTracking().FirstAsync(x => x.Id == id);
                    return Problema.Con(409, "llamado.yaAtendido", "Ese llamado ya fue atendido.",
                        new { nombre = atendido.NombreAtendio ?? "", hora = atendido.HoraAtencion?.ToString("O") ?? "" });
                }
                return Results.Ok(Dto(l));
            })
            .WithName("AtenderLlamado").Produces<LlamadoDto>().Para(Rol.Inspector, Rol.Supervisor);
    }

    private static LlamadoDto Dto(Llamado l) =>
        new(l.Id, l.Base, l.Puesto, l.Cabina, l.Texto, l.Estado, l.NombreCreador, l.Hora, l.NombreAtendio, l.HoraAtencion);
}
