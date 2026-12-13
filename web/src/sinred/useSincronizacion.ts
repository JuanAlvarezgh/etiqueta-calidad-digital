import { useQueryClient } from '@tanstack/react-query'
import { useLiveQuery } from 'dexie-react-hooks'
import { useEffect, useState } from 'react'
import { bd, type Pendiente } from './cola'
import { alSincronizar, sincronizar } from './envio'

// Mantiene la cola andando: al volver la red, al reconectar el tiempo real y cada 15 s si queda algo.
// Cuando se aplica algo, se refrescan las pantallas con lo que el servidor guardó.
export function useSincronizacion(usuario: string, enLinea: boolean) {
  const cliente = useQueryClient()
  const [sincronizando, setSincronizando] = useState(false)

  useEffect(() => alSincronizar((aplicados) => {
    setSincronizando(false)
    if (aplicados > 0) void cliente.invalidateQueries()
  }), [cliente])

  useEffect(() => {
    const intentar = () => { setSincronizando(true); void sincronizar() }
    window.addEventListener('online', intentar)
    const t = window.setInterval(() => { if (navigator.onLine) void sincronizar() }, 15_000)
    return () => { window.removeEventListener('online', intentar); window.clearInterval(t) }
  }, [])

  // El tiempo real volvió: casi seguro hay red otra vez.
  useEffect(() => { if (enLinea) void sincronizar() }, [enLinea])

  const pendientes = usePendientes(usuario)
  return { pendientes, sincronizando }
}

// Lo que esta persona tiene guardado en el dispositivo, en vivo.
export function usePendientes(usuario: string | null | undefined): Pendiente[] {
  return useLiveQuery(async () => {
    if (!usuario) return []
    try {
      return await bd.pendientes.where({ usuario }).sortBy('secuencia')
    } catch {
      return []
    }
  }, [usuario]) ?? []
}
