using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Secuencial;

// Una fila tal como viene de la hoja: prefijo, lote, destino, versión y cantidad. El modelo se deduce de la versión;
// si no se reconoce, la persona lo escribe.
public sealed record FilaSecuencialDto(string Prefijo, string Lote, string Destino, string Version, int Cantidad, string? Modelo = null);
public sealed record PeticionSecuencial(Guid EventoId, DateOnly Fecha, string Turno, FilaSecuencialDto[] Filas);
public sealed record PeticionBorrarLote(Guid EventoId, DateOnly Fecha, string Prefijo, string Lote);
public sealed record CargaSecuencialDto(int Lotes, int Carros, string PrimeraCabina, string UltimaCabina);
public sealed record LoteResumenDto(string Turno, string Prefijo, string Lote, string Destino, string Version, string Modelo, int Cantidad,
    int Asignados, int Certificados, int PrimeraSecuencia);

public static class EndpointsSecuencial
{
    public static void MapearSecuencial(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/secuencial").WithTags("secuencial");

        // Lotes de un día en el orden del secuencial, con cuántos carros ya pasaron por base rodante.
        g.MapGet("", async (DateOnly? fecha, ContextoEtiqueta db, Ejecutor ej) =>
            {
                var dia = fecha ?? ej.HoyEnPlanta();
                var carros = await db.Carros.AsNoTracking().Where(c => c.FechaProgramada == dia)
                    .Select(c => new
                    {
                        c.TurnoProgramado, c.Prefijo, c.Lote, c.Destino, c.VersionComercial, c.Modelo, c.CantidadLote, c.Secuencia,
                        Asignado = c.VoBos.Any(v => v.Recuadro == Recuadro.Sanop),
                        Certificado = c.Certificacion != null,
                    })
                    .ToListAsync();
                var lotes = carros.GroupBy(c => (c.Prefijo, c.Lote))
                    .Select(l => new LoteResumenDto(l.First().TurnoProgramado!, l.Key.Prefijo!, l.Key.Lote!, l.First().Destino!, l.First().VersionComercial!,
                        l.First().Modelo, l.First().CantidadLote ?? l.Count(), l.Count(c => c.Asignado), l.Count(c => c.Certificado), l.Min(c => c.Secuencia)))
                    .OrderBy(l => l.PrimeraSecuencia).ToList();
                return Results.Ok(lotes);
            })
            .WithName("Secuencial").Produces<List<LoteResumenDto>>().Para(Rol.Preparador, Rol.Supervisor, Rol.Administrador);

        // Carga el secuencial de un día y turno. Cada lote crea sus carros al final de la secuencia de la planta.
        // La cabina, el VIN y el color los da SANOP en la planta; aquí son sintéticos y estables.
        g.MapPost("", async (PeticionSecuencial p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                if (await ej.YaAplicadoAsync(p.EventoId)) return Problema.Con(409, "secuencial.yaCargado", "Ese secuencial ya se cargó.");
                if (p.Filas is not { Length: > 0 }) throw new ReglaDeNegocioException("secuencial.sinFilas", "No hay filas para cargar.");

                var lotes = new List<(LoteSecuencial Lote, string Modelo)>();
                for (var i = 0; i < p.Filas.Length; i++)
                {
                    var f = p.Filas[i];
                    try
                    {
                        var lote = LoteSecuencial.Crear(p.Fecha, p.Turno, f.Prefijo, f.Lote, f.Destino, f.Version, f.Cantidad);
                        var modelo = Modelos.Normalizar(f.Modelo) ?? Modelos.DeVersion(lote.Version)
                            ?? throw new ReglaDeNegocioException("secuencial.modelo", $"No se reconoce el modelo de la versión «{lote.Version}»: escríbalo.", new { version = lote.Version });
                        if (lotes.Any(x => x.Lote.Prefijo == lote.Prefijo && x.Lote.Numero == lote.Numero))
                            throw new ReglaDeNegocioException("secuencial.loteRepetido", $"El lote {lote.Prefijo} {lote.Numero} está dos veces.", new { prefijo = lote.Prefijo, lote = lote.Numero });
                        lotes.Add((lote, modelo));
                    }
                    catch (ReglaDeNegocioException e)
                    {
                        // El mismo mensaje, con la fila en la que está el problema.
                        var datos = new Dictionary<string, string>(e.Mensaje.Datos) { ["fila"] = (i + 1).ToString() };
                        throw new ReglaDeNegocioException(e.Mensaje with { Texto = $"Fila {i + 1}: {e.Mensaje.Texto}", Datos = datos });
                    }
                }

                var claves = lotes.Select(x => x.Lote.Prefijo + " " + x.Lote.Numero).ToList();
                var repetido = await db.Carros.Where(c => c.FechaProgramada == p.Fecha && claves.Contains(c.Prefijo + " " + c.Lote))
                    .Select(c => new { c.Prefijo, c.Lote }).FirstOrDefaultAsync();
                if (repetido is not null)
                    throw new ReglaDeNegocioException("secuencial.loteYaCargado", $"El lote {repetido.Prefijo} {repetido.Lote} ya está cargado para esa fecha.", new { prefijo = repetido.Prefijo!, lote = repetido.Lote! });

                var siguiente = (await db.Carros.MaxAsync(c => (int?)c.Secuencia) ?? 58215) + 1;
                var primera = siguiente;
                foreach (var (lote, modelo) in lotes)
                    for (var posicion = 1; posicion <= lote.Cantidad; posicion++, siguiente++)
                    {
                        var carro = new Carro(siguiente.ToString(), Modelos.VinSintetico(modelo, siguiente), modelo, Modelos.ColorSintetico(modelo, siguiente),
                            siguiente, $"44{siguiente:D6}", p.Fecha);
                        carro.Programar(lote, posicion);
                        db.Carros.Add(carro);
                    }

                var total = siguiente - primera;
                if (!await ej.GuardarAsync(p.EventoId, "secuencial", null, BaseLinea.Soldadura,
                        new { fecha = p.Fecha, turno = lotes[0].Lote.Turno, lotes = lotes.Count, carros = total }, null, http))
                    return Problema.Con(409, "secuencial.yaCargado", "Ese secuencial ya se cargó.");
                return Results.Ok(new CargaSecuencialDto(lotes.Count, total, primera.ToString(), (siguiente - 1).ToString()));
            })
            .WithName("CargarSecuencial").Produces<CargaSecuencialDto>().Para(Rol.Preparador, Rol.Supervisor, Rol.Administrador);

        // Corrige un lote mal cargado: solo mientras ningún carro suyo haya pasado por base rodante.
        g.MapPost("/borrar", async (PeticionBorrarLote p, HttpContext http, Ejecutor ej, ContextoEtiqueta db) =>
            {
                var prefijo = (p.Prefijo ?? "").Trim().ToUpperInvariant();
                var lote = (p.Lote ?? "").Trim().ToUpperInvariant();
                var carros = await db.Carros.Where(c => c.FechaProgramada == p.Fecha && c.Prefijo == prefijo && c.Lote == lote).ToListAsync();
                if (carros.Count == 0) return Problema.Con(404, "secuencial.loteNoExiste", $"El lote {prefijo} {lote} no está en ese día.", new { prefijo, lote });
                if (carros.Any(c => c.VoBoDe(Recuadro.Sanop) is not null || c.TarjetaActual is not null))
                    throw new ReglaDeNegocioException("secuencial.loteEnUso", $"El lote {prefijo} {lote} ya tiene carros en la línea: no se puede borrar.", new { prefijo, lote });
                db.Carros.RemoveRange(carros);
                await ej.GuardarAsync(p.EventoId, "secuencial-borrado", null, BaseLinea.Soldadura, new { fecha = p.Fecha, prefijo, lote, carros = carros.Count }, null, http);
                return Results.Ok(new { borrados = carros.Count });
            })
            .WithName("BorrarLote").Para(Rol.Preparador, Rol.Supervisor, Rol.Administrador);
    }
}
