using Etiqueta.Api.Comun;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Etiqueta.Api.Sesion;

// Las sesiones abiertas de la planta: se abren al entrar, se confirman en cada petición y se cierran al salir
// o desde administración. Cerrar una avisa en el acto al celular por el tiempo real, para que vuelva al ingreso.
public sealed class RegistroSesiones(ContextoEtiqueta db, IMemoryCache recuerdo, TimeProvider reloj, IHubContext<HubPlanta> hub)
{
    // Cuánto se recuerda que una sesión sigue abierta sin volver a la base. Cerrarla la borra del recuerdo
    // en esta instancia; si la API corre en varias, las demás se enteran a más tardar en este tiempo.
    private static readonly TimeSpan Recordar = TimeSpan.FromSeconds(10);

    public static string Grupo(Guid sesion) => $"sesion:{sesion}";
    private static string Clave(Guid sesion) => $"sesion-abierta:{sesion}";

    public async Task<SesionPlanta> AbrirAsync(UsuarioPlanta cuenta, string dispositivo, string? aparato, string? ip, DateTimeOffset vence)
    {
        var sesion = new SesionPlanta
        {
            Id = Guid.CreateVersion7(), UsuarioId = cuenta.Id, Dispositivo = Recortar(dispositivo, 60), Aparato = aparato, Ip = ip,
            Inicio = reloj.GetUtcNow(), Vence = vence,
        };
        db.Sesiones.Add(sesion);
        await db.SaveChangesAsync();
        return sesion;
    }

    public async Task<bool> AbiertaAsync(Guid id) =>
        await recuerdo.GetOrCreateAsync(Clave(id), async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Recordar;
            var ahora = reloj.GetUtcNow();
            return await db.Sesiones.AnyAsync(s => s.Id == id && s.CerradaEn == null && s.Vence > ahora);
        });

    // Marca como cerradas las sesiones abiertas que cumplan el filtro. No guarda: quien llama guarda junto
    // con su evento y después llama a AvisarAsync con lo que devuelve.
    public async Task<List<Guid>> MarcarCerradasAsync(Func<IQueryable<SesionPlanta>, IQueryable<SesionPlanta>> filtro, CierreSesion cierre, Usuario? quien)
    {
        var ahora = reloj.GetUtcNow();
        var abiertas = await filtro(db.Sesiones.Where(s => s.CerradaEn == null && s.Vence > ahora)).ToListAsync();
        foreach (var s in abiertas)
        {
            s.CerradaEn = ahora;
            s.Cierre = cierre;
            s.CerradaPor = quien?.Id;
            s.NombreCerro = quien?.Nombre;
        }
        return abiertas.Select(s => s.Id).ToList();
    }

    public async Task AvisarAsync(IEnumerable<Guid> cerradas, CierreSesion cierre)
    {
        foreach (var id in cerradas)
        {
            recuerdo.Remove(Clave(id));
            await hub.Clients.Group(Grupo(id)).SendAsync("sesionCerrada", new { cierre = cierre.ToString() });
        }
    }

    private static string Recortar(string s, int largo) => s.Length > largo ? s[..largo] : s;
}
