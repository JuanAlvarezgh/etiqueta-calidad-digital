import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { v7 as uuidv7 } from 'uuid'
import i18n from '@/i18n'
import { tc } from '@/i18n/textos'
import { enviar, type Meta, type OpcionesEnvio } from '@/sinred/envio'
import { api, datos } from './cliente'
import type { components } from './esquema'

type E = components['schemas']
export type Carro = E['CarroDto']
export type Defecto = E['DefectoDto']
export type VoBo = E['VoBoDto']
export type BaseLinea = NonNullable<E['BaseLinea']>
export type Recuadro = E['Recuadro']
export type EstadoDefecto = E['EstadoDefecto']
export type CarroResumen = E['CarroResumenDto']
export type CarroEnCola = E['CarroEnColaDto']
export type PorValidar = E['PorValidarDto']
export type Llamado = E['LlamadoDto']
export type Secuencia = E['SecuenciaDto']
export type CarroSecuencia = E['CarroSecuenciaDto']
export type Asignacion = E['AsignacionDto']
export type Lote = E['LoteDto']
export type LoteResumen = E['LoteResumenDto']
export type Perfil = E['PerfilDto']
export type LotesDelDia = E['LotesDelDiaDto']
export type ResumenTurno = E['ResumenTurnoDto']
export type Actividad = E['ActividadDto']

// Cada acción en la línea lleva un identificador propio: si se reenvía, el servidor no la repite.
export const nuevoEvento = () => uuidv7()

export const claves = {
  carro: (cabina: string) => ['carro', cabina] as const,
  carros: (base?: string) => ['carros', base ?? ''] as const,
  colaRecuperacion: (base?: string) => ['cola', 'recuperacion', base ?? ''] as const,
  colaValidacion: (base?: string) => ['cola', 'validacion', base ?? ''] as const,
  llamados: (base?: string) => ['llamados', base ?? ''] as const,
  misLlamados: ['llamados', 'mios'] as const,
  secuencia: (fecha: string) => ['secuencia', fecha] as const,
  secuencial: (fecha: string) => ['secuencial', fecha] as const,
}

// ---------------------------------------------------------------- Consultas

export function useCarro(cabina: string | undefined) {
  return useQuery({
    queryKey: claves.carro(cabina ?? ''),
    queryFn: async () => datos(await api.GET('/api/carros/{cabina}', { params: { path: { cabina: cabina! } } })),
    enabled: !!cabina,
  })
}

export function useCarrosEnBase(base: BaseLinea | undefined) {
  return useQuery({
    queryKey: claves.carros(base),
    queryFn: async () => datos(await api.GET('/api/carros', { params: { query: { base } } })),
    enabled: !!base,
  })
}

export function useColaRecuperacion(base?: BaseLinea) {
  return useQuery({
    queryKey: claves.colaRecuperacion(base),
    queryFn: async () => datos(await api.GET('/api/colas/recuperacion', { params: { query: { base } } })),
  })
}

export function useColaValidacion(base?: BaseLinea) {
  return useQuery({
    queryKey: claves.colaValidacion(base),
    queryFn: async () => datos(await api.GET('/api/colas/validacion', { params: { query: { base } } })),
  })
}

export function useLlamados(base?: BaseLinea) {
  return useQuery({
    queryKey: claves.llamados(base),
    queryFn: async () => datos(await api.GET('/api/llamados', { params: { query: { base, abiertos: true } } })),
  })
}

export function useMisLlamados() {
  return useQuery({ queryKey: claves.misLlamados, queryFn: async () => datos(await api.GET('/api/llamados/mios')) })
}

// Lo que pasó en la planta desde una hora, acción por acción (supervisión y TI). Se refresca con cada aviso.
export function useActividad(desde: string | null) {
  return useQuery({
    queryKey: ['actividad', desde ?? ''],
    queryFn: async () => datos(await api.GET('/api/actividad', { params: { query: { desde: desde ?? undefined } } })),
    enabled: !!desde,
    placeholderData: (anterior) => anterior,
  })
}

// El secuencial completo del día (fecha AAAA-MM-DD de la planta): lo asignado sigue en la lista aunque el carro avance.
export function useSecuencia(fecha: string) {
  return useQuery({
    queryKey: claves.secuencia(fecha),
    queryFn: async () => datos(await api.GET('/api/secuencia/turno', { params: { query: { fecha } } })),
    placeholderData: (anterior) => anterior,
  })
}

// Los lotes cargados para un día, con cuántos carros ya pasaron por base rodante.
export function useSecuencial(fecha: string) {
  return useQuery({
    queryKey: claves.secuencial(fecha),
    queryFn: async () => datos(await api.GET('/api/secuencial', { params: { query: { fecha } } })),
  })
}

// «Carros como este suelen tener…»: no cambia minuto a minuto.
export function usePerfilCarro(cabina: string | undefined) {
  return useQuery({
    queryKey: ['perfil', cabina ?? ''],
    queryFn: async () => datos(await api.GET('/api/carros/{cabina}/perfil', { params: { path: { cabina: cabina! } } })),
    enabled: !!cabina,
    staleTime: 10 * 60_000,
  })
}

// ---------------------------------------------------------------- Acciones

// Toda acción sobre un carro devuelve el carro completo: se pone en caché y se refrescan las listas.
// Si no hay red, la acción queda en la cola del dispositivo (GuardadoLocal) y se envía sola al volver.
function useAccionCarro<A>(armar: (args: A) => { ruta: string; cuerpo: Record<string, unknown>; meta: Meta; opciones?: OpcionesEnvio }) {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: (args: A) => {
      const { ruta, cuerpo, meta, opciones } = armar(args)
      return enviar<Carro>(ruta, { eventoId: nuevoEvento(), ...cuerpo }, meta, opciones)
    },
    onSuccess: (carro) => {
      cliente.setQueryData(claves.carro(carro.cabina), carro)
      void cliente.invalidateQueries({ queryKey: ['cola'] })
      void cliente.invalidateQueries({ queryKey: ['carros'] })
      void cliente.invalidateQueries({ queryKey: ['llamados'] })
    },
  })
}

const seg = encodeURIComponent

// Sin red, solo se guarda el escaneo de un carro que este dispositivo ya conoce. La cabina viaja con él:
// si al volver la red la tarjeta ya está en otro carro, el servidor no lo aplica a ese carro.
export function useLeerTarjeta() {
  return useAccionCarro(({ tarjeta, uidNfc, cabina }: { tarjeta: string; uidNfc?: string; cabina?: string }) => ({
    ruta: `/api/tarjetas/${seg(tarjeta)}/lectura`,
    cuerpo: { uidNfc: uidNfc ?? null, cabina: cabina ?? null },
    meta: { descripcion: i18n.t('cola.lectura', { tarjeta }), cabina, accion: 'lectura' },
    opciones: { encolable: cabina !== undefined, sinRed: i18n.t('sinred.soloCarrosVistos') },
  }))
}

export function useRegistrarDefecto() {
  return useAccionCarro((p: { cabina: string; base: BaseLinea; pieza?: string; celda?: string; sistema?: string; problema: string; descripcion?: string }) => ({
    ruta: `/api/carros/${seg(p.cabina)}/defectos`,
    cuerpo: {
      base: p.base, pieza: p.pieza ?? null, celda: p.celda ?? null, sistema: p.sistema ?? null, problema: p.problema,
      descripcion: p.descripcion?.trim() ? p.descripcion.trim() : null,
    },
    meta: {
      descripcion: i18n.t('cola.defecto', { problema: tc(p.problema), donde: p.sistema ? tc(p.sistema) : `${p.pieza ?? ''} ${p.celda ?? ''}`.trim(), cabina: p.cabina }),
      cabina: p.cabina, accion: 'defecto',
    },
  }))
}

export type AccionDefecto = 'confirmar' | 'descartar' | 'recuperar' | 'deshacer' | 'validar' | 'rechazar' | 'anular' | 'reabrir'

export function useAccionDefecto() {
  return useAccionCarro(({ id, accion, motivo, cabina, descripcion }: { id: string; accion: AccionDefecto; motivo?: string; cabina?: string; descripcion?: string }) => ({
    ruta: `/api/defectos/${seg(id)}/${accion}`,
    cuerpo: { motivo: motivo ?? null },
    meta: {
      descripcion: `${i18n.t(`acciones.${accion}`)}: ${descripcion ?? i18n.t('cola.unDefecto')}${cabina ? ` · ${i18n.t('carro.cabina', { cabina })}` : ''}`,
      cabina, defectoId: id, accion,
    },
  }))
}

export function useDarVoBo() {
  return useAccionCarro((p: { cabina: string; recuadro: Recuadro; resultado: 'Ok' | 'Nok'; detalle?: string; datos?: string }) => ({
    ruta: `/api/carros/${seg(p.cabina)}/vobo/${p.recuadro}`,
    cuerpo: { resultado: p.resultado, detalle: p.detalle ?? null, datos: p.datos ?? null },
    meta: {
      descripcion: i18n.t('cola.vobo', { recuadro: i18n.t(`recuadros.${p.recuadro}`), resultado: p.resultado === 'Ok' ? 'OK' : 'NOK', cabina: p.cabina }),
      cabina: p.cabina, accion: 'vobo',
    },
  }))
}

export function useConfirmarChasis() {
  return useAccionCarro(({ cabina, coincide }: { cabina: string; coincide: boolean }) => ({
    ruta: `/api/carros/${seg(cabina)}/confirmar-chasis`,
    cuerpo: { coincide },
    meta: { descripcion: i18n.t(coincide ? 'cola.chasisOk' : 'cola.chasisNo', { cabina }), cabina, accion: 'chasis' },
  }))
}

// Asignar exige red. Sin cabina, el servidor elige el siguiente carro del secuencial de la fecha;
// con cabina, va al carro que eligió la persona (modo manual). La lista se actualiza al instante con la respuesta.
export function useAsignarTarjeta(fecha: string) {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: ({ tarjeta, cabina }: { tarjeta: string; cabina?: string }) =>
      enviar<Asignacion>(`/api/tarjetas/${seg(tarjeta)}/asignar`, { eventoId: nuevoEvento(), fecha, cabina: cabina ?? null },
        { descripcion: i18n.t('cola.asignar', { tarjeta }) }, { encolable: false }),
    onSuccess: (a) => {
      cliente.setQueryData<Secuencia>(claves.secuencia(fecha), (s) => s && {
        ...s,
        asignados: s.carros.some((c) => c.cabina === a.cabina && c.estado === 'Pendiente') ? s.asignados + 1 : s.asignados,
        carros: s.carros.map((c) => c.cabina === a.cabina
          ? { ...c, tarjeta: a.tarjeta, estado: 'Asignado' as const, asignadaEn: a.hora, asignadaPor: a.por }
          : c),
      })
      void cliente.invalidateQueries({ queryKey: ['secuencia'] })
      void cliente.invalidateQueries({ queryKey: ['secuencial'] })
    },
  })
}

export function useCargarSecuencial() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async (p: { fecha: string; turno: string; filas: { prefijo: string; lote: string; destino: string; version: string; cantidad: number; modelo?: string | null }[] }) =>
      datos(await api.POST('/api/secuencial', { body: { eventoId: nuevoEvento(), ...p } })),
    onSuccess: () => {
      void cliente.invalidateQueries({ queryKey: ['secuencial'] })
      void cliente.invalidateQueries({ queryKey: ['secuencia'] })
    },
  })
}

export function useBorrarLote() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async (p: { fecha: string; prefijo: string; lote: string }) =>
      datos(await api.POST('/api/secuencial/borrar', { body: { eventoId: nuevoEvento(), ...p } })),
    onSuccess: () => {
      void cliente.invalidateQueries({ queryKey: ['secuencial'] })
      void cliente.invalidateQueries({ queryKey: ['secuencia'] })
    },
  })
}

export function useLlamar() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: ({ cabina, texto }: { cabina?: string; texto: string }) =>
      enviar<Llamado>('/api/llamados', { eventoId: nuevoEvento(), cabina: cabina ?? null, texto }, { descripcion: i18n.t('cola.llamado', { texto: tc(texto) }), cabina, accion: 'llamado' }),
    onSuccess: () => void cliente.invalidateQueries({ queryKey: ['llamados'] }),
  })
}

export function useAtenderLlamado() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: (id: string) =>
      enviar<Llamado>(`/api/llamados/${seg(id)}/atender`, { eventoId: nuevoEvento() }, { descripcion: i18n.t('cola.atender'), accion: 'atender' }),
    onSuccess: () => void cliente.invalidateQueries({ queryKey: ['llamados'] }),
  })
}

export function useCarrosEnUbicacion(ubicacion: Carro['ubicacion']) {
  return useQuery({
    queryKey: ['carros', 'ubicacion', ubicacion],
    queryFn: async () => datos(await api.GET('/api/carros', { params: { query: { ubicacion } } })),
  })
}

export function useRegistrarFicha() {
  return useAccionCarro((p: { cabina: string; sistema: string; piezasIntervenidas: string[] }) => ({
    ruta: `/api/carros/${seg(p.cabina)}/ficha`,
    // La pantalla solo habilita el sello con los tres chequeos marcados; el servidor lo vuelve a exigir.
    cuerpo: { sistema: p.sistema, chequeo: { retoqueHecho: true, controlRealizado: true, sinDanosAlrededor: true }, piezasIntervenidas: p.piezasIntervenidas },
    meta: { descripcion: i18n.t('cola.ficha', { sistema: tc(p.sistema), cabina: p.cabina }), cabina: p.cabina, accion: 'ficha' },
  }))
}

// Firma reforzada: exige estar en línea y la contraseña otra vez. Nunca pasa por la cola sin red.
export function useCertificar() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async (p: { cabina: string; contrasena: string; chequeo: string[] }) =>
      datos(await api.POST('/api/carros/{cabina}/certificar', {
        params: { path: { cabina: p.cabina } },
        body: { eventoId: nuevoEvento(), contrasena: p.contrasena, chequeo: p.chequeo },
      })),
    onSuccess: (r) => {
      cliente.setQueryData(claves.carro(r.carro.cabina), r.carro)
      void cliente.invalidateQueries({ queryKey: ['carros'] })
    },
  })
}

export function useReglas() {
  return useQuery({ queryKey: ['reglas'], queryFn: async () => datos(await api.GET('/api/reglas')), staleTime: Infinity })
}

export type Conteos = E['ConteosDto']
export type Trazabilidad = E['TrazabilidadDto']
export type Prediccion = E['PrediccionDto']
export type VistaTurno = 'actual' | 'anterior'

// El tablero se vuelve a pedir con cada aviso del servidor; mientras llega, se mantiene lo anterior
// (sin parpadeo ni pantallas vacías).
export function useConteos(turno: VistaTurno) {
  return useQuery({
    queryKey: ['tablero', 'conteos', turno],
    queryFn: async () => datos(await api.GET('/api/tablero/conteos', { params: { query: { turno } } })),
    placeholderData: (anterior) => anterior,
  })
}

export function useTrazabilidad(turno: VistaTurno) {
  return useQuery({
    queryKey: ['tablero', 'trazabilidad', turno],
    queryFn: async () => datos(await api.GET('/api/tablero/trazabilidad', { params: { query: { turno } } })),
    placeholderData: (anterior) => anterior,
  })
}

export function usePrediccion(turno: VistaTurno, comparar: string) {
  return useQuery({
    queryKey: ['tablero', 'prediccion', turno, comparar],
    queryFn: async () => datos(await api.GET('/api/tablero/prediccion', { params: { query: { turno, comparar } } })),
    placeholderData: (anterior) => anterior,
  })
}

// Predicción por lote: qué suele fallar en los carros como los de cada lote del día.
export function useLotes(fecha: string) {
  return useQuery({
    queryKey: ['tablero', 'lotes', fecha],
    queryFn: async () => datos(await api.GET('/api/tablero/lotes', { params: { query: { fecha } } })),
    placeholderData: (anterior) => anterior,
  })
}

export function useResumen(fecha?: string, turno?: string) {
  return useQuery({
    queryKey: ['tablero', 'resumen', fecha ?? '', turno ?? ''],
    queryFn: async () => datos(await api.GET('/api/tablero/resumen', { params: { query: { fecha, turno } } })),
    placeholderData: (anterior) => anterior,
  })
}

export type Garantia = E['GarantiaDto']
export type ResultadoBusqueda = E['ResultadoBusquedaDto']

export function useBuscarGarantia(q: string) {
  return useQuery({
    queryKey: ['garantia', 'buscar', q],
    queryFn: async () => datos(await api.GET('/api/garantia/buscar', { params: { query: { q } } })),
    enabled: q.trim().length >= 3,
  })
}

export function useGarantia(cabina: string | undefined) {
  return useQuery({
    queryKey: ['garantia', cabina],
    queryFn: async () => datos(await api.GET('/api/garantia/{cabina}', { params: { path: { cabina: cabina! } } })),
    enabled: !!cabina,
  })
}
