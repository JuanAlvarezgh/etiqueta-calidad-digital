using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Etiqueta.Dominio;

// Huella de la hoja certificada: SHA-256 de un documento canónico con todo lo que la hoja de papel
// guardaba (cabecera, defectos con su historia y sus sellos, los 14 Vo. Bo., la ficha y la firma final).
// Se calcula al certificar y se vuelve a calcular cuando garantía abre el carro: si alguien cambió una
// sola fila en la base, no coincide. Siguiente paso: encadenar las huellas del día y firmarlas (ancla diaria).
public static class HuellaDeHoja
{
    public const string Version = "hoja-v1";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private sealed record DocMovimiento(string Accion, Guid Usuario, string Nombre, string? Sello, string Hora, string? Detalle);
    // La descripción entra solo si existe: así las hojas certificadas antes de que existiera conservan su huella.
    private sealed record DocDefecto(Guid Id, string Base, string? Pieza, string? Celda, string? Sistema, string Problema, string? Puesto,
        string Estado, string? SelloRecuperacion, string? SelloValidacion, string CreadoEn, IReadOnlyList<DocMovimiento> Historial,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Descripcion);
    private sealed record DocVoBo(string Recuadro, string Resultado, string? Detalle, string? Datos, Guid Usuario, string Nombre, string Hora);
    private sealed record DocFicha(string Sistema, string[] Piezas, Guid Usuario, string Sello, string Hora);
    private sealed record Doc(string Version, string Cabina, string Vin, string Modelo, string Color, int Secuencia, string Orden, string FechaAlta,
        string? Motor, IReadOnlyList<DocDefecto> Defectos, IReadOnlyList<DocVoBo> VoBos, IReadOnlyList<DocFicha> Ficha,
        Guid? CertificadoPor, string? CertificadoNombre, string? CertificadoEn);

    public static string Calcular(Carro c)
    {
        var doc = new Doc(Version, c.Cabina, c.Vin, c.Modelo, c.Color, c.Secuencia, c.OrdenFabricacion, c.FechaAlta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), c.Motor,
            c.Defectos.OrderBy(d => Instante(d.CreadoEn), StringComparer.Ordinal).ThenBy(d => d.Id).Select(d => new DocDefecto(
                d.Id, d.Base.ToString(), d.Ubicacion.Pieza, d.Ubicacion.Celda, d.Ubicacion.Sistema, d.Problema, d.PuestoOrigen, d.Estado.ToString(),
                d.SelloRecuperacion, d.SelloValidacion, Instante(d.CreadoEn),
                d.Historial.OrderBy(m => Instante(m.Hora), StringComparer.Ordinal).ThenBy(m => m.Accion)
                    .Select(m => new DocMovimiento(m.Accion.ToString(), m.UsuarioId, m.NombreUsuario, m.Sello, Instante(m.Hora), m.Detalle)).ToList(),
                d.Descripcion)).ToList(),
            c.VoBos.OrderBy(v => v.Recuadro).Select(v => new DocVoBo(v.Recuadro.ToString(), v.Resultado.ToString(), v.Detalle, v.Datos, v.UsuarioId, v.NombreUsuario, Instante(v.Hora))).ToList(),
            c.Ficha.OrderBy(f => Instante(f.Hora), StringComparer.Ordinal).ThenBy(f => f.Sistema, StringComparer.Ordinal)
                .Select(f => new DocFicha(f.Sistema, f.PiezasIntervenidas, f.UsuarioId, f.Sello, Instante(f.Hora))).ToList(),
            c.Certificacion?.UsuarioId, c.Certificacion?.NombreUsuario, c.Certificacion is { } k ? Instante(k.Hora) : null);

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(doc, Json));
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    // Instante en UTC con microsegundos (truncados): la misma precisión que guarda PostgreSQL.
    public static string Instante(DateTimeOffset t) =>
        t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);
}
