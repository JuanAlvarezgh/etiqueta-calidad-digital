using Etiqueta.Api.Administracion;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Carros;

public sealed record PeticionChasis(Guid EventoId, bool Coincide, DateTimeOffset? HoraDispositivo = null);
public sealed record PeticionDefecto(Guid EventoId, BaseLinea Base, string? Pieza, string? Celda, string? Sistema, string Problema,
    string? PuestoOrigen = null, DateTimeOffset? HoraDispositivo = null, string? Descripcion = null);

public sealed record PeticionAccion(Guid EventoId, string? Motivo = null, DateTimeOffset? HoraDispositivo = null);
public sealed record PeticionVoBo(Guid EventoId, Resultado Resultado, string? Detalle = null, string? Datos = null, DateTimeOffset? HoraDispositivo = null);
public sealed record PeticionFicha(Guid EventoId, string Sistema, ChequeoFicha Chequeo, string[] PiezasIntervenidas, DateTimeOffset? HoraDispositivo = null);
public sealed record PeticionCertificar(Guid EventoId, string Contrasena, string[] Chequeo);
public sealed record CertificadoDto(CarroDto Carro, string? TarjetaLiberada);

public static class EndpointsCarros
{
    // Problemas que, además del defecto, llaman a alguien.
    private static readonly string[] ProblemasQueLlaman = ["otro: avisar al supervisor", "la pieza llegó dañada"];

    // Texto del llamado cuando un defecto llega después del Vo. Bo. de su base (se traduce como valor de catálogo).
    public const string LlamadoVoBoAnulado = "defecto llegó después del Vo. Bo.";

    private static ListaCatalogo? ListaDeProblemas(BaseLinea b) => b switch
    {
        BaseLinea.Soldadura => ListaCatalogo.ProblemasSoldadura,
        BaseLinea.Pintura => ListaCatalogo.ProblemasPintura,
        BaseLinea.Ensamble => ListaCatalogo.ProblemasEnsamble,
        BaseLinea.Madc => ListaCatalogo.ProblemasMadc,
        _ => null,
    };

    public static void MapearCarros(this IEndpointRouteBuilder rutas)
    {
        var carros = rutas.MapGroup("/carros").WithTags("carros");

        carros.MapGet("/{cabina}", async (string cabina, ContextoEtiqueta db, Ejecutor ej) =>
                await db.CarroCompletoAsync(cabina) is { } c
                    ? Results.Ok(Dtos.Carro(c, ej.HoyEnPlanta()))
                    : Problema.Con(404, "carro.noExiste", $"La cabina {cabina} no existe.", new { cabina }))
            .WithName("Carro").Produces<CarroDto>().ProducesProblem(404)
            .Para([.. Roles.Linea, Rol.Garantia]);

        carros.MapGet("", async (UbicacionCarro? ubicacion, [FromQuery(Name = "base")] BaseLinea? baseLinea, ContextoEtiqueta db) =>
            {
                var q = db.Carros.AsNoTracking().Where(c => c.Certificacion == null && c.TarjetaActual != null);
                if (ubicacion is { } u) q = q.Where(c => c.Ubicacion == u);
                if (baseLinea is { } b)
                {
                    var enLaBase = UbicacionesDe(b);
                    q = q.Where(c => enLaBase.Contains(c.Ubicacion));
                }
                var lista = await q.OrderBy(c => c.Secuencia).Take(300).Select(c => new CarroResumenDto(
                        c.Cabina, c.Modelo, c.Color, c.Secuencia, c.TarjetaActual, c.Ubicacion,
                        c.Defectos.Count(d => d.Estado == EstadoDefecto.Reportado || d.Estado == EstadoDefecto.Pendiente || d.Estado == EstadoDefecto.Recuperado),
                        c.Defectos.Count(d => d.Estado == EstadoDefecto.Recuperado),
                        c.VoBos.Count(),
                        c.VoBos.Any(v => v.Recuadro == Recuadro.Madc && v.Resultado == Resultado.Ok),
                        c.FechaAlta,
                        c.FechaProgramada == null ? null : new LoteDto(c.FechaProgramada.Value, c.TurnoProgramado!, c.Prefijo!, c.Lote!,
                            c.PosicionLote!.Value, c.CantidadLote!.Value, c.Destino!, c.VersionComercial!)))
                    .ToListAsync();
                return Results.Ok(lista);
            })
            .WithName("Carros").Produces<List<CarroResumenDto>>()
            .Para(Rol.Inspector, Rol.Recuperador, Rol.ControlFinal, Rol.PagadorFinal, Rol.Supervisor);

        carros.MapPost("/{cabina}/confirmar-chasis", (string cabina, PeticionChasis p, HttpContext http, Ejecutor ej) =>
                ej.SobreCarroAsync(http, cabina, p.EventoId, "chasis", new { p.Coincide }, p.HoraDispositivo, (carro, quien, hora) =>
                {
                    carro.ConfirmarChasis(quien, p.Coincide, hora);
                    return Task.CompletedTask;
                }))
            .WithName("ConfirmarChasis").Produces<CarroDto>().Para(Rol.Inspector);

        carros.MapPost("/{cabina}/defectos", (string cabina, PeticionDefecto p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
                ej.SobreCarroAsync(http, cabina, p.EventoId, "defecto", p, p.HoraDispositivo, async (carro, quien, hora) =>
                {
                    // El problema sale de la lista de calidad de esa base. Se acepta también uno que se desactivó
                    // después: un envío que estuvo guardado sin red no se pierde por un cambio en la lista.
                    var problema = p.Problema?.Trim() ?? "";
                    ValidadorDeTextos.Validar(problema, "problema", Defecto.LargoProblema, obligatorio: true);
                    if (ListaDeProblemas(p.Base) is { } lista && !await db.ValoresCatalogo.AsNoTracking().AnyAsync(v => v.Lista == lista && v.Texto == problema))
                        throw new ReglaDeNegocioException("defecto.problemaNoExiste", "Ese problema no está en la lista de calidad de esta base.", new { problema, @base = p.Base });
                    var ubicacion = string.IsNullOrWhiteSpace(p.Sistema)
                        ? Ubicacion.EnPieza(p.Pieza?.Trim().ToUpperInvariant() ?? "", p.Celda?.Trim().ToUpperInvariant())
                        : Ubicacion.EnSistema(p.Sistema.Trim());
                    var teniaVoBo = Recuadros.DeBase(p.Base) is { } recuadro && carro.VoBoDe(recuadro) is { Resultado: Resultado.Ok };
                    // El id del defecto es el eventoId: un reenvío encuentra el mismo defecto.
                    var d = carro.RegistrarDefecto(p.EventoId, p.Base, ubicacion, problema, quien, hora, p.PuestoOrigen, p.Descripcion);
                    // Si la base ya había dado su Vo. Bo., el dominio lo deja sin efecto y aquí se avisa al inspector y al supervisor.
                    if (teniaVoBo)
                        db.Llamados.Add(Llamado.Crear(Guid.CreateVersion7(), quien, cabina, LlamadoVoBoAnulado, hora));
                    else if (quien.Rol == Rol.Operario || ProblemasQueLlaman.Contains(d.Problema))
                        db.Llamados.Add(Llamado.Crear(Guid.CreateVersion7(), quien, cabina, $"{d.Problema} · {d.Ubicacion}", hora));
                }))
            .WithName("RegistrarDefecto").Produces<CarroDto>().Para(Rol.Operario, Rol.Inspector);

        carros.MapPost("/{cabina}/vobo/{recuadro}", (string cabina, Recuadro recuadro, PeticionVoBo p, HttpContext http, Ejecutor ej) =>
                ej.SobreCarroAsync(http, cabina, p.EventoId, "vobo", new { recuadro, p.Resultado, p.Detalle, p.Datos }, p.HoraDispositivo,
                    (carro, quien, hora) =>
                    {
                        carro.DarVoBo(recuadro, p.Resultado, p.Detalle, p.Datos, quien, hora);
                        return Task.CompletedTask;
                    }))
            .WithName("DarVoBo").Produces<CarroDto>().Para(Rol.Inspector, Rol.ControlFinal);

        carros.MapPost("/{cabina}/ficha", (string cabina, PeticionFicha p, HttpContext http, Ejecutor ej) =>
                ej.SobreCarroAsync(http, cabina, p.EventoId, "ficha", p, p.HoraDispositivo, (carro, quien, hora) =>
                {
                    carro.RegistrarFicha(p.Sistema, p.Chequeo, p.PiezasIntervenidas ?? [], quien, hora);
                    return Task.CompletedTask;
                }))
            .WithName("RegistrarFicha").Produces<CarroDto>().Para(Rol.Recuperador);

        // Firma reforzada: la contraseña se pide otra vez en la misma petición. Exige estar en línea:
        // nunca pasa por la cola sin red y la contraseña nunca se guarda en el evento.
        carros.MapPost("/{cabina}/certificar", async (string cabina, PeticionCertificar p, HttpContext http, Ejecutor ej,
                IServicioSesion sesion, ContextoEtiqueta db) =>
            {
                if (!await sesion.VerificarContrasenaAsync(http.User, p.Contrasena ?? ""))
                    return Problema.Con(422, "certificar.contrasena", "La contraseña no coincide: no se certificó.");

                string? liberada = null;
                var exigido = await EndpointsCatalogos.ActivosAsync(db, ListaCatalogo.ChequeoEntrega);
                var r = await ej.SobreCarroAsync(http, cabina, p.EventoId, "certificacion", new { chequeo = p.Chequeo }, null,
                    async (carro, quien, hora) =>
                    {
                        liberada = carro.Certificar(quien, p.Chequeo ?? [], hora, exigido);
                        if (liberada is not null && await db.Tarjetas.FindAsync(liberada) is { } t) t.Liberar(hora);
                    });
                return r is IValueHttpResult { Value: CarroDto dto } ? Results.Ok(new CertificadoDto(dto, liberada)) : r;
            })
            .WithName("Certificar").Produces<CertificadoDto>().Para(Rol.PagadorFinal);

        var defectos = rutas.MapGroup("/defectos").WithTags("defectos");

        defectos.MapPost("/{id:guid}/{accion}", async (Guid id, string accion, PeticionAccion p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var cabina = await db.Defectos.Where(d => d.Id == id).Select(d => EF.Property<string>(d, "cabina")).FirstOrDefaultAsync();
                if (cabina is null) return Problema.Con(404, "defecto.noExiste", "Ese defecto no existe.");
                if (!AccionesDefecto.Contains(accion)) return Problema.Con(400, "comun.accionDesconocida", $"Acción desconocida: {accion}.", new { accion });

                return await ej.SobreCarroAsync(http, cabina, p.EventoId, accion, new { defecto = id, p.Motivo }, p.HoraDispositivo,
                    (carro, quien, hora) =>
                    {
                        switch (accion)
                        {
                            case "confirmar": carro.ConfirmarReporte(id, quien, hora); break;
                            case "descartar": carro.DescartarReporte(id, quien, p.Motivo ?? "", hora); break;
                            case "recuperar": carro.RecuperarDefecto(id, quien, hora); break;
                            case "deshacer": carro.DeshacerRecuperacion(id, quien, hora); break;
                            case "validar": carro.ValidarDefecto(id, quien, hora); break;
                            case "rechazar": carro.RechazarDefecto(id, quien, p.Motivo, hora); break;
                            case "anular":
                                if (!Enum.TryParse<MotivoAnulacion>(p.Motivo, out var motivo))
                                    throw new ReglaDeNegocioException("defecto.elijaMotivoAnulacion", "Elija el motivo de la anulación.");
                                carro.AnularDefecto(id, quien, motivo, hora);
                                break;
                            case "reabrir": carro.ReabrirDefecto(id, quien, p.Motivo ?? "", hora); break;
                        }
                        return Task.CompletedTask;
                    });
            })
            .WithName("AccionDefecto").Produces<CarroDto>().Para(Rol.Inspector, Rol.Recuperador, Rol.Supervisor);
    }

    private static readonly string[] AccionesDefecto = ["confirmar", "descartar", "recuperar", "deshacer", "validar", "rechazar", "anular", "reabrir"];

    public static UbicacionCarro[] UbicacionesDe(BaseLinea b) => b switch
    {
        BaseLinea.Soldadura => [UbicacionCarro.Soldadura],
        BaseLinea.Pintura => [UbicacionCarro.StockPintura, UbicacionCarro.Pintura],
        BaseLinea.Ensamble => [UbicacionCarro.Ensamble],
        BaseLinea.ControlesFinales => [UbicacionCarro.Controles],
        BaseLinea.Madc => [UbicacionCarro.Madc],
        _ => [],
    };
}
