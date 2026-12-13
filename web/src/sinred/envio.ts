import { ErrorApi, errorDe, type Problema } from '@/api/cliente'
import i18n from '@/i18n'
import { CREDENCIALES, url } from '@/nativo/plataforma'
import { bd, encolar, hayPendientes, usuarioDeLaSesion } from './cola'

// La acción no llegó al servidor, pero quedó guardada en el dispositivo y se enviará sola al volver la red.
// Las pantallas la muestran en ámbar, no como un error.
export class GuardadoLocal extends Error {
  readonly eventoId: string

  constructor(eventoId: string) {
    super('Guardado en el dispositivo: se envía solo cuando vuelva la red.')
    this.eventoId = eventoId
  }
}

export interface Meta { descripcion: string; cabina?: string; defectoId?: string; accion?: string }

const CABECERAS = { 'Content-Type': 'application/json', 'X-Etiqueta': '1' }

async function errorDeRespuesta(r: Response): Promise<ErrorApi> {
  try {
    return errorDe(r.status, (await r.json()) as Problema)
  } catch {
    return new ErrorApi(r.status, `Error ${r.status}`)
  }
}

// Fallas que no son culpa de la acción: el servidor se está reiniciando o no se alcanza.
const esTransitorio = (estado: number) => estado === 502 || estado === 503 || estado === 504

// Envía en línea; si no hay red, guarda en la cola. Lo nuevo nunca se adelanta a lo que ya espera en la cola:
// el servidor tiene que recibir las acciones en el orden en que pasaron (primero el sello, después el OK).
export interface OpcionesEnvio { encolable?: boolean; sinRed?: string }

export async function enviar<T>(ruta: string, cuerpo: Record<string, unknown>, meta: Meta,
  { encolable = true, sinRed = i18n.t('sinred.necesitaRed') }: OpcionesEnvio = {}): Promise<T> {
  const conHora = { ...cuerpo, horaDispositivo: new Date().toISOString() }
  const eventoId = String(cuerpo.eventoId)
  const guardar = async () => {
    await encolar({ eventoId, ruta, cuerpo: conHora, ...meta })
    void sincronizar()
    throw new GuardadoLocal(eventoId)
  }

  if (encolable && !navigator.onLine) return guardar()
  if (encolable && (await hayPendientes())) {
    await sincronizar()
    if (await hayPendientes()) return guardar()
  }
  let r: Response
  try {
    r = await fetch(url(ruta), { method: 'POST', headers: CABECERAS, credentials: CREDENCIALES, body: JSON.stringify(conHora) })
  } catch {
    if (encolable) return guardar()
    throw new ErrorApi(0, sinRed)
  }
  if (encolable && esTransitorio(r.status)) return guardar()
  if (!r.ok) throw await errorDeRespuesta(r)
  return (await r.json()) as T
}

// ---------------------------------------------------------------- Sincronización

type Oyente = (aplicados: number) => void
const oyentes = new Set<Oyente>()
export const alSincronizar = (f: Oyente) => { oyentes.add(f); return () => { oyentes.delete(f) } }

let enCurso: Promise<void> | null = null

// Envía la cola en orden, una acción a la vez, marcada como diferida (el servidor respeta su hora).
// Lo aceptado o repetido se borra; lo rechazado queda visible con su motivo para que la persona decida.
export function sincronizar(): Promise<void> {
  if (enCurso) return enCurso
  enCurso = (async () => {
    const usuario = usuarioDeLaSesion()
    if (!usuario || !navigator.onLine) return
    let aplicados = 0
    try {
      const lista = await bd.pendientes.where({ usuario, estado: 'pendiente' }).sortBy('secuencia')
      for (const p of lista) {
        let r: Response
        try {
          r = await fetch(url(p.ruta), { method: 'POST', headers: { ...CABECERAS, 'X-Diferido': '1' }, credentials: CREDENCIALES, body: JSON.stringify(p.cuerpo) })
        } catch {
          break // sigue sin red
        }
        if (r.ok) {
          await bd.pendientes.delete(p.eventoId)
          aplicados++
          continue
        }
        // Sesión vencida o algo pasajero: se reintenta después, sin perder el orden.
        if (r.status === 401 || esTransitorio(r.status) || r.status >= 500) {
          await bd.pendientes.update(p.eventoId, { intentos: p.intentos + 1 })
          break
        }
        const error = await errorDeRespuesta(r)
        // Un choque al mismo tiempo con otra persona («comun.conflicto») se reintenta unas pocas veces. Cualquier
        // otro 409 es definitivo (por ejemplo, «ya lo atendió M. Castro»): queda rechazado con su motivo y la
        // cola sigue con lo demás, para que un llamado no deje sin enviar los sellos y defectos que vienen detrás.
        if (r.status === 409 && error.mensaje?.codigo === 'comun.conflicto' && p.intentos < 3) {
          await bd.pendientes.update(p.eventoId, { intentos: p.intentos + 1 })
          break
        }
        await bd.pendientes.update(p.eventoId, { estado: 'rechazado', motivo: error.detalle, mensaje: error.mensaje })
      }
    } finally {
      oyentes.forEach((f) => f(aplicados))
    }
  })().finally(() => { enCurso = null })
  return enCurso
}

export async function descartar(eventoId: string) {
  await bd.pendientes.delete(eventoId)
}
