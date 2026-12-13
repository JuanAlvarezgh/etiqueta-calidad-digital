using Etiqueta.Dominio;
using Etiqueta.Dominio.Tablero;

namespace Etiqueta.Api.Tablero;

public sealed record TurnoTableroDto(string Id, DateOnly Dia, DateTimeOffset Inicio, DateTimeOffset Fin, DateTimeOffset Hasta,
    int Transcurridos, int Duracion, bool Anterior, int TurnosDeReferencia);

public sealed record CabeceraTablero(TurnoTableroDto Turno, bool Sinteticos);

// ---------------------------------------------------------------- 1. Conteos

public sealed record UbicacionDto(UbicacionCarro Ubicacion, int Carros);
public sealed record HoraDto(string Hora, int? Real, double Normal, double? Proyectado);
public sealed record BaseDto(BaseLinea Base, int Defectos, double Normal);

public sealed record ConteosDto(
    CabeceraTablero Cabecera, int Notificados, double NotificadosNormal, int SinDefectos, int Defectos, double DefectosNormal,
    IReadOnlyList<UbicacionDto> EnLinea, int LlamadosAbiertos, IReadOnlyList<HoraDto> PorHora, IReadOnlyList<BaseDto> PorBase);

// ---------------------------------------------------------------- 2. Trazabilidad

public sealed record ConteoDto(string Nombre, int Cantidad);
public sealed record ParetoDto(BaseLinea Base, string Problema, int Hoy, double Normal, bool MasDeLoNormal,
    IReadOnlyList<ConteoDto> PorPuesto, IReadOnlyList<ConteoDto> PorModelo, Mensaje ParaDecidir);
public enum EtapaEspera { RecuperacionSoldadura, RecuperacionPintura, RecuperacionEnsamble, ColaMadc, TrabajoMadc, FirmaPagador }
public sealed record EsperaDto(EtapaEspera Etapa, double? Minutos, double? Normal);
public sealed record RepeticionDto(BaseLinea Base, string Problema, string Donde, IReadOnlyList<string> Cabinas, MotivoRepeticion Motivo, DateTimeOffset Hora);
public sealed record CalorDto(BaseLinea Base, string Pieza, int Cantidad);
public enum TipoAlerta { MasDeLoNormal, FalsaAlarmaEvitada, Repeticion, CierreEnLote }
public sealed record AlertaDto(DateOnly Dia, string Turno, TipoAlerta Tipo, Mensaje Mensaje, Mensaje? ParaDecidir = null);

public sealed record TrazabilidadDto(
    CabeceraTablero Cabecera, IReadOnlyList<ParetoDto> Pareto, Mensaje Resumen, IReadOnlyList<EsperaDto> Esperas,
    IReadOnlyList<RepeticionDto> Repeticiones, IReadOnlyList<CalorDto> Calor, IReadOnlyList<AlertaDto> AlertasRecientes);

// ---------------------------------------------------------------- 3. Predicción y comparación

public sealed record RangoDto(int Valor, int Minimo, int Maximo);
public sealed record AciertoDto(DateOnly Dia, int Pronostico, int Minimo, int Maximo, int Real);
public sealed record EsperadoDto(BaseLinea Base, string Problema, double Esperado, int Minimo, int Maximo);
public sealed record MasDeLoNormalDto(BaseLinea Base, string Problema, int Hoy, double Normal, Mensaje ParaDecidir);
public enum FilaComparacion { Notificados, PorCien, ColaMadc, Llamados, DefectoComun }
// Hoy y Antes van sin formato (números con punto, o el nombre del problema): cada idioma los formatea. Nulo = sin dato.
public sealed record FilaComparacionDto(FilaComparacion Fila, string? Hoy, string? Antes, bool? Mejor);
public sealed record ComparacionDto(string Contra, bool SinDato, IReadOnlyList<FilaComparacionDto> Filas);

public sealed record PrediccionDto(
    CabeceraTablero Cabecera, RangoDto Turno, RangoDto Dia, AciertoDto? Ayer, double RitmoPorHora,
    IReadOnlyList<EsperadoDto> DefectosEsperados, IReadOnlyList<MasDeLoNormalDto> MasDeLoNormal, ComparacionDto Comparacion);
