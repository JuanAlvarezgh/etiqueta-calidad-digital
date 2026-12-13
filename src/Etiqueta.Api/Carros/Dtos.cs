using Etiqueta.Dominio;

namespace Etiqueta.Api.Carros;

public sealed record MovimientoDto(AccionDefecto Accion, string Nombre, string? Sello, DateTimeOffset Hora, string? Detalle);

public sealed record DefectoDto(
    Guid Id, BaseLinea Base, string? Pieza, string? Celda, string? Sistema, string Problema, string? PuestoOrigen, string? Descripcion, EstadoDefecto Estado,
    string? SelloRecuperacion, string? SelloValidacion, string RegistradoPor, string? RecuperadoPor, DateTimeOffset CreadoEn,
    IReadOnlyList<MovimientoDto> Historial);

public sealed record VoBoDto(
    Recuadro Recuadro, string Nombre, Resultado? Resultado, string? Detalle, string? Datos, string? Usuario, DateTimeOffset? Hora,
    bool Habilitado, Mensaje? Motivo);

public sealed record FichaDto(string Sistema, string[] PiezasIntervenidas, string Sello, DateTimeOffset Hora);

public sealed record CertificacionDto(string Nombre, DateTimeOffset Hora);

// El lote del secuencial del que salió el carro: «AOM 247 · 2 de 4 · KWID MY26 6A · MEX».
public sealed record LoteDto(DateOnly Fecha, string Turno, string Prefijo, string Numero, int Posicion, int Cantidad, string Destino, string Version);

public sealed record CarroDto(
    string Cabina, string Vin, string Modelo, string Color, int Secuencia, string OrdenFabricacion, string? Motor,
    string? Tarjeta, UbicacionCarro Ubicacion, BaseLinea? BaseActual, bool ChasisConfirmado, int DiasEnPlanta, CargaBateria Bateria,
    CertificacionDto? Certificacion, IReadOnlyList<DefectoDto> Defectos, IReadOnlyList<VoBoDto> VoBos, IReadOnlyList<FichaDto> Ficha, LoteDto? Lote);

// Para las listas. «Listo» = sin nada abierto y con los 14 Vo. Bo., el de MADC incluido: lo puede certificar el pagador.
public sealed record CarroResumenDto(
    string Cabina, string Modelo, string Color, int Secuencia, string? Tarjeta, UbicacionCarro Ubicacion, int Abiertos, int PorValidar,
    int VoBosRegistrados, bool VoBoMadc, DateOnly FechaAlta, LoteDto? Lote = null)
{
    public bool Listo => Abiertos == 0 && VoBoMadc && VoBosRegistrados == 14;
}

public static class Dtos
{
    public static CarroDto Carro(Carro c, DateOnly hoy)
    {
        var dias = c.DiasEnPlanta(hoy);
        return new CarroDto(
            c.Cabina, c.Vin, c.Modelo, c.Color, c.Secuencia, c.OrdenFabricacion, c.Motor, c.TarjetaActual,
            c.Ubicacion, c.BaseActual, c.ChasisConfirmado, dias, Reglas.Bateria(dias),
            c.Certificacion is { } k ? new CertificacionDto(k.NombreUsuario, k.Hora) : null,
            c.Defectos.OrderBy(d => d.CreadoEn).Select(Defecto).ToList(),
            Recuadros.Orden.Select(r =>
            {
                var v = c.VoBoDe(r);
                var (puede, motivo) = c.PuedeDarVoBo(r);
                return new VoBoDto(r, Recuadros.Nombre(r), v?.Resultado, v?.Detalle, v?.Datos, v?.NombreUsuario, v?.Hora, puede, motivo);
            }).ToList(),
            c.Ficha.OrderBy(f => f.Hora).Select(f => new FichaDto(f.Sistema, f.PiezasIntervenidas, f.Sello, f.Hora)).ToList(),
            Lote(c));
    }

    public static LoteDto? Lote(Carro c) => c.FechaProgramada is { } f
        ? new LoteDto(f, c.TurnoProgramado ?? "", c.Prefijo ?? "", c.Lote ?? "", c.PosicionLote ?? 0, c.CantidadLote ?? 0, c.Destino ?? "", c.VersionComercial ?? "")
        : null;

    public static DefectoDto Defecto(Defecto d) => new(
        d.Id, d.Base, d.Ubicacion.Pieza, d.Ubicacion.Celda, d.Ubicacion.Sistema, d.Problema, d.PuestoOrigen, d.Descripcion, d.Estado,
        d.SelloRecuperacion, d.SelloValidacion,
        d.Historial.FirstOrDefault()?.NombreUsuario ?? "",
        d.RecuperadoPor is null ? null : d.Historial.LastOrDefault(m => m.Accion == AccionDefecto.Recuperado)?.NombreUsuario,
        d.CreadoEn,
        d.Historial.OrderBy(m => m.Hora).Select(m => new MovimientoDto(m.Accion, m.NombreUsuario, m.Sello, m.Hora, m.Detalle)).ToList());
}
