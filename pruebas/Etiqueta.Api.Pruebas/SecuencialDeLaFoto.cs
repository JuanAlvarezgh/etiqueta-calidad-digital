namespace Etiqueta.Api.Pruebas;

// El secuencial que imprimió la planta para un turno A (foto de octubre de 2026): 46 lotes, 181 carros.
// Prefijo, lote, destino, versión y cantidad, en el orden de la hoja.
public static class SecuencialDeLaFoto
{
    public static readonly (string Prefijo, string Lote, string Destino, string Version, int Cantidad)[] Filas =
    [
        ("ABB", "1432", "COL", "4X4", 4), ("ABE", "1071", "COL", "HR16 4X2", 4), ("ABD", "720", "COL", "HR13 CVTX", 4),
        ("IB", "2476", "COL", "LOGAN", 4), ("IB", "2477", "COL", "LOGAN", 4), ("IB", "2478", "COL", "LOGAN", 4),
        ("ABB", "1433", "COL", "4X4", 4), ("ABE", "1072", "COL", "HR16 4X2", 4), ("ABD", "721", "COL", "HR13 CVTX", 4),
        ("IB", "2479", "COL", "LOGAN", 4), ("IB", "2480", "COL", "LOGAN", 4), ("IB", "2481", "COL", "LOGAN", 4),
        ("ABB", "1434", "COL", "4X4", 4), ("ABE", "1073", "COL", "HR16 4X2", 4), ("ABD", "722", "COL", "HR13 CVTX", 4),
        ("AOK", "16", "COL", "KWID MY26 6A", 4), ("AOM", "246", "MEX", "KWID MY26 6A", 4), ("AOM", "247", "MEX", "KWID MY26 6A", 4),
        ("AOM", "248", "MEX", "KWID MY26 6A", 4), ("AOM", "249", "MEX", "KWID MY26 6A", 4),
        ("IB", "2482", "COL", "LOGAN", 4), ("IB", "2483", "COL", "LOGAN", 4), ("IB", "2484", "COL", "LOGAN", 4),
        ("ABB", "1435", "COL", "4X4", 4), ("ABF", "1482", "COL", "HR16 4X2", 4), ("ABE", "1074", "ECU", "HR16 4X2", 4),
        ("AOM", "250", "MEX", "KWID MY26 6A", 4), ("AOM", "251", "MEX", "KWID MY26 6A", 4), ("AOM", "252", "MEX", "KWID MY26 6A", 4),
        ("ABB", "1436", "COL", "4X4", 4), ("ABE", "1075", "COL", "HR16 4X2", 4), ("ABF", "1483", "COL", "HR16 4X2", 4),
        ("ABD", "723", "COL", "HR13 CVTX", 4), ("AON", "120", "MEX", "KWID MY26 6A", 4), ("AON", "121", "MEX", "KWID MY26 6A", 4),
        ("AON", "122", "MEX", "KWID MY26 6A", 4), ("AOX", "35", "COL", "KWID MY26 6A", 4),
        ("ABB", "1437", "COL", "4X4", 4), ("ABE", "1076", "ECU", "HR16 4X2", 4), ("ABE", "1077", "ECU", "HR16 4X2", 4),
        ("ABD", "724", "COL", "HR13 CVTX", 4), ("AOP", "34", "MEX", "KWID MY26 6A", 4), ("AOP", "35", "MEX", "KWID MY26 6A", 4),
        ("AOP", "36", "MEX", "KWID MY26 6A", 4), ("ABB", "1438", "COL", "4X4", 4), ("ABB", "1439", "ECU", "4X4", 1),
    ];

    public static object[] Cuerpo() => [.. Filas.Select(f => new { prefijo = f.Prefijo, lote = f.Lote, destino = f.Destino, version = f.Version, cantidad = f.Cantidad })];
}
