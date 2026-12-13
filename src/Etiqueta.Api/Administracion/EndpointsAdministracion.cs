using System.Security.Claims;
using System.Security.Cryptography;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Administracion;

public sealed record UsuarioAdminDto(
    string Usuario, string Nombre, string Iniciales, Rol Rol, BaseLinea? Base, string? Puesto, string Idioma,
    bool Activo, bool DebeCambiarClave, string? Sello, int SesionesAbiertas, DateTimeOffset? UltimoIngreso);
public sealed record ClaveTemporalDto(UsuarioAdminDto Usuario, string ClaveTemporal);
public sealed record PeticionNuevoUsuario(Guid EventoId, string Usuario, string Nombre, string Iniciales, Rol Rol, BaseLinea? Base, string? Puesto, string Idioma);
public sealed record PeticionEditarUsuario(Guid EventoId, string Nombre, BaseLinea? Base, string? Puesto, string Idioma);
public sealed record PeticionAdmin(Guid EventoId);

public sealed record SesionAdminDto(Guid Id, string Usuario, string Nombre, Rol Rol, BaseLinea? Base, string Dispositivo, string? Aparato, string? Ip,
    DateTimeOffset Inicio, DateTimeOffset Vence, bool EsLaMia);

public sealed record ValorAdminDto(Guid Id, ListaCatalogo Lista, string Texto, string? Pt, string? En, string? Ko, string? Fr, int Orden, bool Activo);
public sealed record PeticionNuevoValor(Guid EventoId, string Texto, string? Pt, string? En, string? Ko, string? Fr = null);
public sealed record PeticionEditarValor(Guid EventoId, string? Pt, string? En, string? Ko, bool Activo, string? Fr = null);
public sealed record PeticionOrden(Guid EventoId, Guid[] Ids);

public sealed record ChipDto(string Numero, string Chip, EstadoTarjeta Estado, string? Cabina);
// Nueva: la tarjeta no existía y quedó dada de alta. Anterior: el chip que tenía antes, si se cambió.
public sealed record ChipRegistradoDto(ChipDto Tarjeta, bool Nueva, string? Anterior);
public sealed record PeticionChip(Guid EventoId, string Chip);

// Administración de la planta: personas, sesiones abiertas, las listas que define calidad y las tarjetas.
// Solo el rol administrador. Cada cambio queda en eventos con quién lo hizo y cuándo; nunca se guarda una contraseña.
public static class EndpointsAdministracion
{
    public static void MapearAdministracion(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/admin").WithTags("administracion");
        MapearUsuarios(g);
        MapearSesiones(g);
        MapearCatalogos(g);
        MapearTarjetas(g);
    }

    // ---------------------------------------------------------------- Personas

    private static void MapearUsuarios(RouteGroupBuilder g)
    {
        g.MapGet("/usuarios", async (ContextoEtiqueta db, TimeProvider reloj) => await ListarAsync(db, reloj.GetUtcNow()))
            .WithName("UsuariosAdmin").Para(Rol.Administrador);

        g.MapPost("/usuarios", async (PeticionNuevoUsuario p, HttpContext http, Ejecutor ej, ContextoEtiqueta db,
                IPasswordHasher<UsuarioPlanta> hasher, ILookupNormalizer normalizador, TimeProvider reloj) =>
            {
                var usuario = (p.Usuario ?? "").Trim().ToLowerInvariant();
                var iniciales = (p.Iniciales ?? "").Trim().ToUpperInvariant();
                var puesto = Limpio(p.Puesto);
                Cuentas.ValidarNueva(usuario, iniciales, p.Rol, p.Nombre ?? "", p.Base, puesto, p.Idioma ?? "");
                if (await db.Users.AnyAsync(u => u.NormalizedUserName == normalizador.NormalizeName(usuario)))
                    throw new ReglaDeNegocioException("usuario.existe", $"Ya hay una cuenta «{usuario}».", new { usuario });
                await ExigirSelloLibreAsync(db, p.Rol, iniciales, puesto, null);

                var cuenta = new UsuarioPlanta
                {
                    Id = Guid.CreateVersion7(), UserName = usuario, NormalizedUserName = normalizador.NormalizeName(usuario),
                    SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString(), LockoutEnabled = true,
                    Nombre = p.Nombre!.Trim(), Iniciales = iniciales, Rol = p.Rol, Base = p.Base, Puesto = puesto, Idioma = p.Idioma!,
                    DebeCambiarClave = true,
                };
                var clave = ClaveTemporal();
                cuenta.PasswordHash = hasher.HashPassword(cuenta, clave);
                db.Users.Add(cuenta);
                if (!await ej.GuardarAsync(p.EventoId, "admin.usuario.crear", null, null,
                        new { usuario, cuenta.Nombre, iniciales, rol = p.Rol, @base = p.Base, puesto }, null, http))
                    return Repetida();
                return Results.Ok(new ClaveTemporalDto(Dto(cuenta, 0, null), clave));
            })
            .WithName("CrearUsuario").Produces<ClaveTemporalDto>().Para(Rol.Administrador);

        g.MapPut("/usuarios/{usuario}", async (string usuario, PeticionEditarUsuario p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var cuenta = await CuentaAsync(db, usuario);
                var puesto = Limpio(p.Puesto);
                Cuentas.ValidarDatos(cuenta.Rol, p.Nombre ?? "", p.Base, puesto, p.Idioma ?? "");
                if (cuenta.Activo) await ExigirSelloLibreAsync(db, cuenta.Rol, cuenta.Iniciales, puesto, cuenta.Id);
                cuenta.Nombre = p.Nombre!.Trim();
                cuenta.Base = p.Base;
                cuenta.Puesto = puesto;
                cuenta.Idioma = p.Idioma!;
                if (!await ej.GuardarAsync(p.EventoId, "admin.usuario.editar", null, null,
                        new { usuario = cuenta.UserName, cuenta.Nombre, @base = p.Base, puesto, idioma = p.Idioma }, null, http))
                    return Repetida();
                return Results.Ok(await DtoAsync(db, cuenta, ej.Ahora()));
            })
            .WithName("EditarUsuario").Produces<UsuarioAdminDto>().Para(Rol.Administrador);

        g.MapPost("/usuarios/{usuario}/desactivar", async (string usuario, PeticionAdmin p, HttpContext http, Ejecutor ej,
                ContextoEtiqueta db, RegistroSesiones sesiones) =>
            {
                var cuenta = await CuentaAsync(db, usuario);
                ExigirOtraPersona(http, cuenta);
                cuenta.Activo = false;
                var cerradas = await sesiones.MarcarCerradasAsync(q => q.Where(s => s.UsuarioId == cuenta.Id), CierreSesion.CuentaDesactivada, http.User.Usuario());
                if (!await ej.GuardarAsync(p.EventoId, "admin.usuario.desactivar", null, null, new { usuario = cuenta.UserName, sesiones = cerradas.Count }, null, http))
                    return Repetida();
                await sesiones.AvisarAsync(cerradas, CierreSesion.CuentaDesactivada);
                return Results.Ok(await DtoAsync(db, cuenta, ej.Ahora()));
            })
            .WithName("DesactivarUsuario").Produces<UsuarioAdminDto>().Para(Rol.Administrador);

        g.MapPost("/usuarios/{usuario}/activar", async (string usuario, PeticionAdmin p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var cuenta = await CuentaAsync(db, usuario);
                await ExigirSelloLibreAsync(db, cuenta.Rol, cuenta.Iniciales, cuenta.Puesto, cuenta.Id);
                cuenta.Activo = true;
                if (!await ej.GuardarAsync(p.EventoId, "admin.usuario.activar", null, null, new { usuario = cuenta.UserName }, null, http))
                    return Repetida();
                return Results.Ok(await DtoAsync(db, cuenta, ej.Ahora()));
            })
            .WithName("ActivarUsuario").Produces<UsuarioAdminDto>().Para(Rol.Administrador);

        // Contraseña olvidada o comprometida: una temporal que se entrega en persona. Cierra las sesiones abiertas.
        g.MapPost("/usuarios/{usuario}/restablecer-clave", async (string usuario, PeticionAdmin p, HttpContext http, Ejecutor ej,
                ContextoEtiqueta db, RegistroSesiones sesiones, IPasswordHasher<UsuarioPlanta> hasher) =>
            {
                var cuenta = await CuentaAsync(db, usuario);
                ExigirOtraPersona(http, cuenta);
                var clave = ClaveTemporal();
                cuenta.PasswordHash = hasher.HashPassword(cuenta, clave);
                cuenta.SecurityStamp = Guid.NewGuid().ToString("N");
                cuenta.AccessFailedCount = 0;
                cuenta.LockoutEnd = null;
                cuenta.DebeCambiarClave = true;
                var cerradas = await sesiones.MarcarCerradasAsync(q => q.Where(s => s.UsuarioId == cuenta.Id), CierreSesion.ClaveRestablecida, http.User.Usuario());
                if (!await ej.GuardarAsync(p.EventoId, "admin.usuario.clave", null, null, new { usuario = cuenta.UserName, sesiones = cerradas.Count }, null, http))
                    return Repetida();
                await sesiones.AvisarAsync(cerradas, CierreSesion.ClaveRestablecida);
                return Results.Ok(new ClaveTemporalDto(await DtoAsync(db, cuenta, ej.Ahora()), clave));
            })
            .WithName("RestablecerClave").Produces<ClaveTemporalDto>().Para(Rol.Administrador);

        g.MapPost("/usuarios/{usuario}/cerrar-sesiones", async (string usuario, PeticionAdmin p, HttpContext http, Ejecutor ej,
                ContextoEtiqueta db, RegistroSesiones sesiones) =>
            {
                var cuenta = await CuentaAsync(db, usuario);
                var cerradas = await sesiones.MarcarCerradasAsync(q => q.Where(s => s.UsuarioId == cuenta.Id), CierreSesion.Revocada, http.User.Usuario());
                if (!await ej.GuardarAsync(p.EventoId, "admin.sesion.cerrar", null, null, new { usuario = cuenta.UserName, sesiones = cerradas.Count }, null, http))
                    return Repetida();
                await sesiones.AvisarAsync(cerradas, CierreSesion.Revocada);
                return Results.Ok(await DtoAsync(db, cuenta, ej.Ahora()));
            })
            .WithName("CerrarSesionesUsuario").Produces<UsuarioAdminDto>().Para(Rol.Administrador);
    }

    private static async Task<List<UsuarioAdminDto>> ListarAsync(ContextoEtiqueta db, DateTimeOffset ahora)
    {
        var cuentas = await db.Users.AsNoTracking().OrderBy(u => u.Nombre).ToListAsync();
        var abiertas = await db.Sesiones.AsNoTracking().Where(s => s.CerradaEn == null && s.Vence > ahora)
            .GroupBy(s => s.UsuarioId).Select(x => new { x.Key, Cantidad = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Cantidad);
        var ultimos = await db.Sesiones.AsNoTracking().GroupBy(s => s.UsuarioId)
            .Select(x => new { x.Key, Ultimo = x.Max(s => s.Inicio) }).ToDictionaryAsync(x => x.Key, x => (DateTimeOffset?)x.Ultimo);
        return cuentas.Select(c => Dto(c, abiertas.GetValueOrDefault(c.Id), ultimos.GetValueOrDefault(c.Id))).ToList();
    }

    private static async Task<UsuarioAdminDto> DtoAsync(ContextoEtiqueta db, UsuarioPlanta c, DateTimeOffset ahora)
    {
        var abiertas = await db.Sesiones.CountAsync(s => s.UsuarioId == c.Id && s.CerradaEn == null && s.Vence > ahora);
        var ultimo = await db.Sesiones.Where(s => s.UsuarioId == c.Id).MaxAsync(s => (DateTimeOffset?)s.Inicio);
        return Dto(c, abiertas, ultimo);
    }

    private static UsuarioAdminDto Dto(UsuarioPlanta c, int abiertas, DateTimeOffset? ultimo) => new(
        c.UserName!, c.Nombre, c.Iniciales, c.Rol, c.Base, c.Puesto, c.Idioma, c.Activo, c.DebeCambiarClave,
        Cuentas.Sello(c.Rol, c.Iniciales, c.Puesto), abiertas, ultimo);

    private static async Task<UsuarioPlanta> CuentaAsync(ContextoEtiqueta db, string usuario) =>
        await db.Users.FirstOrDefaultAsync(u => u.UserName == usuario.ToLowerInvariant())
        ?? throw new ReglaDeNegocioException("usuario.noExiste", $"No hay una cuenta «{usuario}».", new { usuario });

    // Un sello identifica a una sola persona activa: el «OK MC» de un inspector o el «R-S1» de un recuperador.
    private static async Task ExigirSelloLibreAsync(ContextoEtiqueta db, Rol rol, string iniciales, string? puesto, Guid? excepto)
    {
        var sello = Cuentas.Sello(rol, iniciales, puesto);
        if (sello is null) return;
        var otra = await db.Users.AsNoTracking()
            .Where(u => u.Activo && u.Rol == rol && u.Id != excepto && (rol == Rol.Inspector ? u.Iniciales == iniciales : u.Puesto == puesto))
            .Select(u => u.Nombre).FirstOrDefaultAsync();
        if (otra is not null)
            throw new ReglaDeNegocioException("usuario.selloRepetido", $"El sello «{sello}» ya es de {otra}.", new { sello, nombre = otra });
    }

    private static void ExigirOtraPersona(HttpContext http, UsuarioPlanta cuenta)
    {
        if (cuenta.Id == Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!))
            throw new ReglaDeNegocioException("usuario.noUnoMismo", "Eso no se hace sobre la propia cuenta: pídaselo a otra persona de administración.");
    }

    // Doce letras y números sin los que se confunden (0 y o, 1 y l), con al menos un número y una letra.
    private static string ClaveTemporal()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyz", numeros = "23456789", todos = letras + numeros;
        while (true)
        {
            var clave = string.Create(12, todos, (destino, t) =>
            {
                for (var i = 0; i < destino.Length; i++) destino[i] = t[RandomNumberGenerator.GetInt32(t.Length)];
            });
            if (clave.Any(char.IsDigit) && clave.Any(char.IsLetter)) return clave;
        }
    }

    // ---------------------------------------------------------------- Sesiones

    private static void MapearSesiones(RouteGroupBuilder g)
    {
        g.MapGet("/sesiones", async (ContextoEtiqueta db, Ejecutor ej, ClaimsPrincipal yo) =>
            {
                var ahora = ej.Ahora();
                var mia = Guid.TryParse(yo.FindFirstValue(Reclamos.Sesion), out var s) ? s : Guid.Empty;
                return await db.Sesiones.AsNoTracking().Where(x => x.CerradaEn == null && x.Vence > ahora)
                    .Join(db.Users, x => x.UsuarioId, u => u.Id, (x, u) => new { x, u })
                    .OrderByDescending(j => j.x.Inicio)
                    .Select(j => new SesionAdminDto(j.x.Id, j.u.UserName!, j.u.Nombre, j.u.Rol, j.u.Base, j.x.Dispositivo, j.x.Aparato, j.x.Ip,
                        j.x.Inicio, j.x.Vence, j.x.Id == mia))
                    .ToListAsync();
            })
            .WithName("SesionesAdmin").Para(Rol.Administrador);

        g.MapPost("/sesiones/{id:guid}/cerrar", async (Guid id, PeticionAdmin p, HttpContext http, Ejecutor ej, ContextoEtiqueta db, RegistroSesiones sesiones) =>
            {
                var sesion = await db.Sesiones.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
                if (sesion is null) return Problema.Con(404, "sesion.noExiste", "Esa sesión no existe.");
                var cerradas = await sesiones.MarcarCerradasAsync(q => q.Where(s => s.Id == id), CierreSesion.Revocada, http.User.Usuario());
                if (!await ej.GuardarAsync(p.EventoId, "admin.sesion.cerrar", null, null, new { sesion = id, sesion.Dispositivo }, null, http))
                    return Repetida();
                await sesiones.AvisarAsync(cerradas, CierreSesion.Revocada);
                return Results.NoContent();
            })
            .WithName("CerrarSesionAdmin").Para(Rol.Administrador);
    }

    // ---------------------------------------------------------------- Catálogos

    private static void MapearCatalogos(RouteGroupBuilder g)
    {
        g.MapGet("/catalogos", async (ContextoEtiqueta db) =>
                await db.ValoresCatalogo.AsNoTracking().OrderBy(v => v.Lista).ThenBy(v => v.Orden).Select(v => DtoValor(v)).ToListAsync())
            .WithName("CatalogosAdmin").Para(Rol.Administrador);

        g.MapPost("/catalogos/{lista}", async (ListaCatalogo lista, PeticionNuevoValor p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var texto = (p.Texto ?? "").Trim();
                // Antes de buscarlo en la base: un carácter nulo hace fallar la consulta misma.
                ValidadorDeTextos.Validar(texto, "texto", 120, obligatorio: false);
                if (texto.Length is 0 or > 120)
                    throw new ReglaDeNegocioException("catalogo.texto", "Escriba el texto en español (hasta 120 letras).");
                var existente = await db.ValoresCatalogo.FirstOrDefaultAsync(v => v.Lista == lista && v.Texto == texto);
                if (existente is not null)
                    throw new ReglaDeNegocioException("catalogo.existe", $"«{texto}» ya está en la lista: actívelo en lugar de crearlo otra vez.", new { texto });
                var orden = await db.ValoresCatalogo.Where(v => v.Lista == lista).MaxAsync(v => (int?)v.Orden) ?? 0;
                var valor = new ValorCatalogo
                {
                    Id = Guid.CreateVersion7(), Lista = lista, Texto = texto, Pt = Limpio(p.Pt), En = Limpio(p.En), Ko = Limpio(p.Ko), Fr = Limpio(p.Fr), Orden = orden + 1,
                };
                db.ValoresCatalogo.Add(valor);
                if (!await ej.GuardarAsync(p.EventoId, "admin.catalogo.crear", null, null, new { lista, texto, valor.Pt, valor.En, valor.Ko, valor.Fr }, null, http))
                    return Repetida();
                return Results.Ok(DtoValor(valor));
            })
            .WithName("CrearValorCatalogo").Produces<ValorAdminDto>().Para(Rol.Administrador);

        g.MapPut("/catalogos/valores/{id:guid}", async (Guid id, PeticionEditarValor p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var valor = await db.ValoresCatalogo.FirstOrDefaultAsync(v => v.Id == id);
                if (valor is null) return Problema.Con(404, "catalogo.noExiste", "Ese valor no existe.");
                if (valor.Activo && !p.Activo && await db.ValoresCatalogo.CountAsync(v => v.Lista == valor.Lista && v.Activo) == 1)
                    throw new ReglaDeNegocioException("catalogo.ultimoActivo", "La lista se queda sin valores: deje al menos uno activo.");
                valor.Pt = Limpio(p.Pt);
                valor.En = Limpio(p.En);
                valor.Ko = Limpio(p.Ko);
                valor.Fr = Limpio(p.Fr);
                valor.Activo = p.Activo;
                if (!await ej.GuardarAsync(p.EventoId, "admin.catalogo.editar", null, null,
                        new { valor.Lista, valor.Texto, valor.Pt, valor.En, valor.Ko, valor.Fr, valor.Activo }, null, http))
                    return Repetida();
                return Results.Ok(DtoValor(valor));
            })
            .WithName("EditarValorCatalogo").Produces<ValorAdminDto>().Para(Rol.Administrador);

        g.MapPut("/catalogos/{lista}/orden", async (ListaCatalogo lista, PeticionOrden p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var valores = await db.ValoresCatalogo.Where(v => v.Lista == lista).ToListAsync();
                if (p.Ids is null || p.Ids.Length != valores.Count || p.Ids.Distinct().Count() != valores.Count || valores.Any(v => !p.Ids.Contains(v.Id)))
                    throw new ReglaDeNegocioException("catalogo.ordenIncompleto", "El orden tiene que traer todos los valores de la lista, una vez cada uno.");
                foreach (var v in valores) v.Orden = Array.IndexOf(p.Ids, v.Id) + 1;
                if (!await ej.GuardarAsync(p.EventoId, "admin.catalogo.orden", null, null, new { lista, orden = valores.OrderBy(v => v.Orden).Select(v => v.Texto) }, null, http))
                    return Repetida();
                return Results.Ok(valores.OrderBy(v => v.Orden).Select(DtoValor).ToList());
            })
            .WithName("OrdenarCatalogo").Produces<List<ValorAdminDto>>().Para(Rol.Administrador);
    }

    // ---------------------------------------------------------------- Tarjetas

    // Programar una tarjeta: la app de Android ya grabó en el chip la dirección de su QR y la comprobó leyéndola;
    // aquí se registra el número de serie de fábrica del chip, con el que la lectura detecta copias.
    // Una tarjeta recién impresa que no existía queda dada de alta, libre en el buzón.
    private static void MapearTarjetas(RouteGroupBuilder g)
    {
        g.MapGet("/tarjetas", async (ContextoEtiqueta db) =>
                await db.Tarjetas.AsNoTracking().Where(t => t.UidNfc != null).OrderBy(t => t.Numero)
                    .Select(t => new ChipDto(t.Numero, t.UidNfc!, t.Estado, t.CabinaActual)).ToListAsync())
            .WithName("TarjetasConChip").Para(Rol.Administrador);

        g.MapPost("/tarjetas/{numero}/chip", async (string numero, PeticionChip p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                numero = numero.Trim().ToUpperInvariant();
                var chip = Tarjeta.NormalizarChip(p.Chip);
                var otra = await db.Tarjetas.AsNoTracking().Where(t => t.UidNfc == chip && t.Numero != numero).Select(t => t.Numero).FirstOrDefaultAsync();
                if (otra is not null)
                    throw new ReglaDeNegocioException("tarjeta.chipEnOtra", $"Ese chip ya está registrado en la tarjeta {otra}. Programe esa tarjeta o use otra.", new { numero = otra });
                var tarjeta = await db.Tarjetas.FirstOrDefaultAsync(t => t.Numero == numero);
                var nueva = tarjeta is null;
                var anterior = tarjeta?.UidNfc is { } antes && antes != chip ? antes : null;
                if (tarjeta is null) db.Tarjetas.Add(tarjeta = new Tarjeta(numero, chip));
                else tarjeta.RegistrarChip(chip);
                if (!await ej.GuardarAsync(p.EventoId, "admin.tarjeta.chip", null, null, new { tarjeta = numero, chip, nueva, anterior }, null, http))
                    return Repetida();
                return Results.Ok(new ChipRegistradoDto(new ChipDto(tarjeta.Numero, chip, tarjeta.Estado, tarjeta.CabinaActual), nueva, anterior));
            })
            .WithName("RegistrarChip").Produces<ChipRegistradoDto>().Para(Rol.Administrador);
    }

    private static ValorAdminDto DtoValor(ValorCatalogo v) => new(v.Id, v.Lista, v.Texto, v.Pt, v.En, v.Ko, v.Fr, v.Orden, v.Activo);

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // El mismo eventoId ya se aplicó (doble toque o reintento): no se repite el cambio.
    private static IResult Repetida() => Problema.Con(409, "comun.repetido", "Ese cambio ya se había aplicado.");
}
