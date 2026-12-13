using System.Text.RegularExpressions;

namespace Etiqueta.Dominio;

// Una fila del secuencial que la planta imprime antes del turno: prefijo, lote, destino, versión y cantidad
// (casi siempre 4 carros iguales). La fecha y el turno dicen qué día y en qué turno se hace.
public sealed partial record LoteSecuencial(DateOnly Fecha, string Turno, string Prefijo, string Numero, string Destino, string Version, int Cantidad)
{
    public const int MaximoPorLote = 20;

    [GeneratedRegex(@"^[A-Z0-9]{1,6}$")]
    private static partial Regex Codigo();

    [GeneratedRegex(@"^[A-Z0-9]{1,10}$")]
    private static partial Regex NumeroDeLote();

    [GeneratedRegex(@"^[A-Z]{2,6}$")]
    private static partial Regex CodigoDestino();

    // Valida y normaliza lo que llega de Excel o escrito a mano: mayúsculas y sin espacios sobrantes.
    public static LoteSecuencial Crear(DateOnly fecha, string? turno, string? prefijo, string? numero, string? destino, string? version, int cantidad)
    {
        string N(string? s) => Regex.Replace((s ?? "").Trim().ToUpperInvariant(), @"\s+", " ");
        var t = N(turno).Replace("T", "");
        var p = N(prefijo);
        var l = N(numero);
        var d = N(destino);
        var v = N(version);
        if (t is not ("A" or "B")) throw new ReglaDeNegocioException("secuencial.turno", "El turno es A o B.");
        if (!Codigo().IsMatch(p)) throw new ReglaDeNegocioException("secuencial.prefijo", $"«{prefijo}» no es un prefijo (letras y números, hasta 6).", new { valor = prefijo ?? "" });
        if (!NumeroDeLote().IsMatch(l)) throw new ReglaDeNegocioException("secuencial.lote", $"«{numero}» no es un número de lote.", new { valor = numero ?? "" });
        if (!CodigoDestino().IsMatch(d)) throw new ReglaDeNegocioException("secuencial.destino", $"«{destino}» no es un destino (COL, MEX, ECU…).", new { valor = destino ?? "" });
        if (v.Length is 0 or > 30) throw new ReglaDeNegocioException("secuencial.version", "Falta la versión del carro.");
        if (cantidad is < 1 or > MaximoPorLote)
            throw new ReglaDeNegocioException("secuencial.cantidad", $"La cantidad va de 1 a {MaximoPorLote}.", new { maximo = MaximoPorLote });
        return new LoteSecuencial(fecha, t, p, l, d, v, cantidad);
    }
}

// Los modelos que se ensamblan en Envigado y lo que se sabe de cada uno.
public static class Modelos
{
    public static readonly string[] Todos = ["Duster", "Kwid", "Logan", "Sandero", "Stepway"];

    // El modelo sale de la versión del secuencial. Las versiones con motor (HR16, HR13) y tracción (4X4, 4X2)
    // son del Duster en la hoja de la planta. Si no se reconoce, la persona elige el modelo en la fila.
    public static string? DeVersion(string? version)
    {
        var v = (version ?? "").ToUpperInvariant();
        if (v.Contains("KWID")) return "Kwid";
        if (v.Contains("LOGAN")) return "Logan";
        if (v.Contains("STEPWAY")) return "Stepway";
        if (v.Contains("SANDERO")) return "Sandero";
        if (v.Contains("DUSTER") || v.Contains("4X4") || v.Contains("4X2") || v.Contains("HR16") || v.Contains("HR13") || v.Contains("CVT")) return "Duster";
        return null;
    }

    public static string? Normalizar(string? modelo) =>
        Todos.FirstOrDefault(m => string.Equals(m, modelo?.Trim(), StringComparison.OrdinalIgnoreCase));

    // Cuarta letra del VIN sintético, según el modelo.
    public static string LetraVin(string modelo) => modelo switch
    {
        "Logan" => "L", "Sandero" => "S", "Stepway" => "T", "Duster" => "D", "Kwid" => "K", _ => "X",
    };

    // Colores comerciales de cada modelo según el catálogo público del fabricante (octubre de 2026).
    // Ninguno se vende en azul. El peso de cada color es supuesto: blancos y grises dominan las ventas.
    private static readonly Dictionary<string, double> PesoColor = new()
    {
        ["Blanco Glacial"] = .32, ["Gris Estrella"] = .26, ["Gris Cassiopée"] = .18,
        ["Negro Nacarado"] = .10, ["Rojo Fuego"] = .09, ["Beige Duna"] = .05,
    };
    private static readonly Dictionary<string, string[]> ColoresDe = new()
    {
        ["Kwid"] = ["Blanco Glacial", "Gris Estrella", "Gris Cassiopée", "Negro Nacarado", "Rojo Fuego"],
        ["Duster"] = ["Blanco Glacial", "Gris Estrella", "Gris Cassiopée"],
        ["Stepway"] = ["Blanco Glacial", "Gris Estrella", "Gris Cassiopée", "Rojo Fuego", "Beige Duna"],
        ["Sandero"] = ["Blanco Glacial", "Gris Estrella", "Gris Cassiopée", "Rojo Fuego"],
        ["Logan"] = ["Blanco Glacial", "Gris Estrella", "Gris Cassiopée", "Negro Nacarado", "Rojo Fuego"],
    };

    // Los colores del modelo con su peso, para elegir uno al azar.
    public static (string Color, double Peso)[] Colores(string modelo)
    {
        var lista = ColoresDe.GetValueOrDefault(modelo, ["Blanco Glacial"]);
        var total = lista.Sum(c => PesoColor[c]);
        return [.. lista.Select(c => (c, PesoColor[c] / total))];
    }

    // El color de un carro cargado desde el secuencial: en la planta lo trae SANOP; aquí es sintético y estable.
    public static string ColorSintetico(string modelo, int secuencia)
    {
        var x = new Random(secuencia).NextDouble();
        foreach (var (color, peso) in Colores(modelo))
        {
            if (x < peso) return color;
            x -= peso;
        }
        return Colores(modelo)[^1].Color;
    }

    public static string VinSintetico(string modelo, int secuencia) => $"9FB{LetraVin(modelo)}S{secuencia:D12}";
}
