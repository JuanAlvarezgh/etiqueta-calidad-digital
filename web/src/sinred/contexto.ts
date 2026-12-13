import { createContext, useContext } from 'react'
import type { Pendiente } from './cola'

export interface EstadoSinRed { pendientes: Pendiente[]; sincronizando: boolean }

export const ContextoSinRed = createContext<EstadoSinRed>({ pendientes: [], sincronizando: false })

export const useSinRed = () => useContext(ContextoSinRed)

// ¿Hay una acción sobre este defecto esperando en la cola? La pantalla no ofrece repetirla.
export const pendienteDe = (pendientes: Pendiente[], defectoId: string) =>
  pendientes.find((p) => p.defectoId === defectoId && p.estado === 'pendiente')
