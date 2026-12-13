using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Sembrador;

// Tarjetas del buzón y carros del secuencial simulado. Datos sintéticos y deterministas:
// la misma semilla da siempre los mismos carros.
public static class PlanDelTurno
{
    // Versiones del secuencial, con los prefijos y destinos de la hoja de la planta (octubre de 2026).
    // Sandero y Stepway no aparecen en esa hoja: sus prefijos son supuestos. La mezcla sigue la producción
    // de 2025 (Duster 47 %, Kwid 26 %, Logan 14 %, Sandero y Stepway 14 %).
    public sealed record VersionPlan(string Version, string Modelo, string Destino, string[] Prefijos, double Peso);

    public static readonly VersionPlan[] Versiones =
    [
        new("4X4", "Duster", "COL", ["ABB"], .12),
        new("4X4", "Duster", "ECU", ["ABB"], .02),
        new("HR16 4X2", "Duster", "COL", ["ABE", "ABF"], .14),
        new("HR16 4X2", "Duster", "ECU", ["ABE"], .04),
        new("HR13 CVTX", "Duster", "COL", ["ABD"], .10),
        new("LOGAN", "Logan", "COL", ["IB"], .14),
        new("KWID MY26 6A", "Kwid", "MEX", ["AOM", "AON", "AOP"], .20),
        new("KWID MY26 6A", "Kwid", "COL", ["AOK", "AOX"], .08),
        new("SANDERO", "Sandero", "COL", ["IS"], .08),
        new("STEPWAY", "Stepway", "COL", ["IT"], .08),
    ];

    // Primer número de lote de cada prefijo al empezar la historia.
    public static Dictionary<string, int> PrimerLote() => new()
    {
        ["ABB"] = 950, ["ABE"] = 600, ["ABF"] = 1200, ["ABD"] = 400, ["IB"] = 1300,
        ["AOK"] = 1, ["AOX"] = 1, ["AOM"] = 1, ["AON"] = 1, ["AOP"] = 1, ["IS"] = 200, ["IT"] = 150,
    };

    public const int CarrosPorLote = 4;
    public const int PrimeraCabina = 58216;

    public static async Task SembrarTarjetasAsync(ContextoEtiqueta db, int cantidad = 800)
    {
        var existentes = (await db.Tarjetas.Select(t => t.Numero).ToListAsync()).ToHashSet();
        var nuevas = Enumerable.Range(1, cantidad).Select(n => $"T-{n:D4}").Where(n => !existentes.Contains(n)).ToList();
        db.Tarjetas.AddRange(nuevas.Select(n => new Tarjeta(n, null)));
        await db.SaveChangesAsync();
        Console.WriteLine($"{nuevas.Count} tarjetas nuevas en el buzón ({cantidad} en total).");
    }

    // Tarjetas impresas para probar en físico (documentos/tarjetas-qr.html). Quedan fuera del buzón simulado:
    // la historia de prueba nunca las usa y siempre arrancan libres, listas para colgar en base rodante.
    public static readonly string[] TarjetasFisicas = [.. Enumerable.Range(901, 10).Select(n => $"T-{n:D4}")];

    public static async Task SembrarTarjetasFisicasAsync(ContextoEtiqueta db)
    {
        var existentes = (await db.Tarjetas.Where(t => TarjetasFisicas.Contains(t.Numero)).Select(t => t.Numero).ToListAsync()).ToHashSet();
        db.Tarjetas.AddRange(TarjetasFisicas.Where(n => !existentes.Contains(n)).Select(n => new Tarjeta(n, null)));
        await db.SaveChangesAsync();
        Console.WriteLine($"Tarjetas físicas {TarjetasFisicas[0]} a {TarjetasFisicas[^1]} en el buzón.");
    }

    // Los chips que se registraron al programar las tarjetas físicas son reales: volver a sembrar la historia
    // no los puede borrar, o habría que programar de nuevo cada tarjeta. Se leen antes y se devuelven al final.
    public static async Task<List<(string Numero, string Chip)>> LeerChipsAsync(ContextoEtiqueta db) =>
        (await db.Tarjetas.Where(t => t.UidNfc != null).Select(t => new { t.Numero, t.UidNfc }).ToListAsync())
            .Select(t => (t.Numero, t.UidNfc!)).ToList();

    public static async Task RestaurarChipsAsync(ContextoEtiqueta db, List<(string Numero, string Chip)> chips)
    {
        if (chips.Count == 0) return;
        var numeros = chips.Select(c => c.Numero).ToList();
        var tarjetas = await db.Tarjetas.Where(t => numeros.Contains(t.Numero)).ToDictionaryAsync(t => t.Numero);
        foreach (var (numero, chip) in chips)
        {
            if (tarjetas.TryGetValue(numero, out var tarjeta)) tarjeta.RegistrarChip(chip);
            else db.Tarjetas.Add(new Tarjeta(numero, chip));
        }
        await db.SaveChangesAsync();
        Console.WriteLine($"{chips.Count} chips registrados se conservaron.");
    }

    // Sin historia: el secuencial de hoy, en lotes de 4, mitad turno A y mitad turno B.
    public static async Task SembrarSecuenciaAsync(ContextoEtiqueta db, DateOnly hoy, int semilla, int cantidad = 240)
    {
        var desde = await db.Carros.MaxAsync(c => (int?)c.Secuencia) is { } max ? max + 1 : PrimeraCabina;
        var azar = new Random(semilla + desde);
        var lotes = PrimerLote();
        var secuencia = desde;
        for (var i = 0; i < cantidad; i += CarrosPorLote)
        {
            var v = Elegir(azar, Versiones);
            var prefijo = v.Prefijos[azar.Next(v.Prefijos.Length)];
            var lote = LoteSecuencial.Crear(hoy, i < cantidad / 2 ? "A" : "B", prefijo, (lotes[prefijo]++).ToString(), v.Destino, v.Version,
                Math.Min(CarrosPorLote, cantidad - i));
            for (var p = 1; p <= lote.Cantidad; p++, secuencia++)
            {
                var carro = new Carro(secuencia.ToString(), Modelos.VinSintetico(v.Modelo, secuencia), v.Modelo,
                    Modelos.ColorSintetico(v.Modelo, secuencia), secuencia, $"44{secuencia:D6}", hoy);
                carro.Programar(lote, p);
                db.Carros.Add(carro);
            }
        }
        await db.SaveChangesAsync();
        Console.WriteLine($"{cantidad} carros en el secuencial de hoy, de la cabina {desde} a la {secuencia - 1}.");
    }

    private static VersionPlan Elegir(Random azar, VersionPlan[] opciones)
    {
        var x = azar.NextDouble();
        foreach (var v in opciones)
        {
            if (x < v.Peso) return v;
            x -= v.Peso;
        }
        return opciones[^1];
    }
}
