using System.Globalization;

namespace Etiqueta.Dominio;

public enum BaseLinea { Soldadura, Pintura, Ensamble, ControlesFinales, Madc }

// Cada persona tiene un solo rol y, por lo tanto, un solo sello: quien recupera no valida.
public enum Rol { Preparador, Operario, Inspector, Recuperador, ControlFinal, PagadorFinal, Supervisor, Garantia, Administrador }

public enum EstadoDefecto { Reportado, Pendiente, Recuperado, Validado, Anulado }

// Listas que administra calidad. Los valores se guardan en español en la historia del carro.
public enum ListaCatalogo
{
    ProblemasSoldadura, ProblemasPintura, ProblemasEnsamble, ProblemasMadc,
    AnomaliasPista, AnomaliasGuaje, AnomaliasPesd, PlanesVigilancia, ChequeoEntrega, PiezasIntervenidas,
}

public enum AccionDefecto { Registrado, Confirmado, Recuperado, Validado, Rechazado, Deshecho, Descartado, Anulado, Reabierto }

// Dónde está el carro ahora. Se calcula con cada escaneo, Vo. Bo. o certificación.
public enum UbicacionCarro { BaseRodante, Soldadura, StockPintura, Pintura, Ensamble, Controles, Madc, Certificado }

// Los 14 recuadros con Vo. Bo. que revisa el pagador final, en el orden de la hoja.
public enum Recuadro { Soldadura, Pintura, Ensamble, Sanop, Motor, Llaves, Pev, Alineacion, Rodaje, Pista, Guaje, Pesd, Vigilancia, Madc }

public enum Resultado { Ok, Nok }

public enum MotivoAnulacion { EscaneoErroneo, Duplicado, CarroEquivocado, CierreSinRetoque }

public sealed record Usuario(Guid Id, string Nombre, string Iniciales, Rol Rol, BaseLinea? Base, string? Puesto);

// Dónde está el defecto: pieza del dibujo de la hoja y celda (Soldadura y Pintura), o sistema (Ensamble y MADC).
public sealed record Ubicacion(string? Pieza, string? Celda, string? Sistema)
{
    public static Ubicacion EnPieza(string pieza, string? celda) => new(pieza, celda, null);
    public static Ubicacion EnSistema(string sistema) => new(null, null, sistema);

    public override string ToString() => Sistema ?? $"{Pieza} {Celda}".Trim();
}

public sealed record Movimiento(AccionDefecto Accion, Guid UsuarioId, string NombreUsuario, string? Sello, DateTimeOffset Hora, string? Detalle = null);

public sealed record Escaneo(Guid UsuarioId, DateTimeOffset Hora);

// Un Vo. Bo. de la hoja: OK o NOK, con la anomalía (Detalle) y los datos leídos (mediciones, códigos).
public sealed record VoBo(Recuadro Recuadro, Resultado Resultado, string? Detalle, string? Datos, Guid UsuarioId, string NombreUsuario, DateTimeOffset Hora);

public sealed record Certificacion(Guid UsuarioId, string NombreUsuario, DateTimeOffset Hora);

public sealed record ChequeoFicha(bool RetoqueHecho, bool ControlRealizado, bool SinDanosAlrededor)
{
    public bool Completo => RetoqueHecho && ControlRealizado && SinDanosAlrededor;
}

// Una línea de la ficha de validación de retoques de MADC, con el sello redondo del recuperador.
public sealed record RegistroFicha(string Sistema, string[] PiezasIntervenidas, Guid UsuarioId, string Sello, DateTimeOffset Hora);

// Mensaje para la persona. La app lo muestra en el idioma de quien lo lee a partir del código y los datos;
// el texto en español queda para los registros y de respaldo si falta una traducción.
public sealed record Mensaje(string Codigo, string Texto, IReadOnlyDictionary<string, string> Datos)
{
    public static Mensaje De(string codigo, string texto, object? datos = null) => new(codigo, texto, Leer(datos));

    // Los datos van como texto invariable (2.5, no 2,5): cada idioma les da su formato al mostrarlos.
    private static Dictionary<string, string> Leer(object? datos) =>
        datos is null ? [] : datos.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(datos) switch
        {
            null => "",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            var v => v.ToString() ?? "",
        });
}

public sealed class ReglaDeNegocioException(Mensaje mensaje) : Exception(mensaje.Texto)
{
    public ReglaDeNegocioException(string codigo, string texto, object? datos = null) : this(Mensaje.De(codigo, texto, datos)) { }

    public Mensaje Mensaje { get; } = mensaje;
}
