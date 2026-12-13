import Dexie, { type EntityTable } from 'dexie'
import type { MensajeApi } from '@/i18n/textos'

// Cola de acciones hechas sin red, guardada en el dispositivo (IndexedDB). Solo guarda acciones de la línea
// (escanear, reportar, sellar, validar, Vo. Bo., llamados): nunca contraseñas ni la certificación del pagador,
// que exige estar en línea.
export interface Pendiente {
  eventoId: string
  secuencia: number
  usuario: string
  ruta: string
  cuerpo: Record<string, unknown>
  descripcion: string
  cabina?: string
  defectoId?: string
  accion?: string
  estado: 'pendiente' | 'rechazado'
  motivo?: string
  mensaje?: MensajeApi
  intentos: number
  creado: string
}

export const bd = new Dexie('etiqueta') as Dexie & { pendientes: EntityTable<Pendiente, 'eventoId'> }
bd.version(1).stores({ pendientes: 'eventoId, secuencia, usuario, estado, cabina, defectoId' })

// La cola es de quien hizo las acciones: si otra persona entra en el mismo celular, no se envían a su nombre.
let usuarioActual: string | null = null
export const establecerUsuario = (u: string | null) => { usuarioActual = u }
export const usuarioDeLaSesion = () => usuarioActual

let contador = 0
export async function encolar(p: Omit<Pendiente, 'secuencia' | 'estado' | 'intentos' | 'creado' | 'usuario'>) {
  if (!usuarioActual) throw new Error('Sin sesión no se puede guardar en el dispositivo.')
  await bd.pendientes.put({
    ...p,
    usuario: usuarioActual,
    secuencia: Date.now() * 1000 + (contador++ % 1000),
    estado: 'pendiente',
    intentos: 0,
    creado: new Date().toISOString(),
  })
}

export async function hayPendientes(): Promise<boolean> {
  if (!usuarioActual) return false
  try {
    return (await bd.pendientes.where({ usuario: usuarioActual, estado: 'pendiente' }).count()) > 0
  } catch {
    return false
  }
}
