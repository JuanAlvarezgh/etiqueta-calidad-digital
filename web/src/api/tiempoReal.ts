import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { url } from '@/nativo/plataforma'
import { marcarCierreRemoto } from '@/sesion/sesion'
import { claves } from './consultas'

interface Cambio { tipo: string; cabina: string | null; base: string | null }

export type EstadoConexion = 'en-linea' | 'reconectando' | 'sin-conexion'

// Escucha los avisos del servidor y vuelve a pedir solo lo que cambió.
// El servidor manda el aviso, no los datos: así nunca se muestra algo distinto de lo guardado.
export function useTiempoReal(): EstadoConexion {
  const cliente = useQueryClient()
  const [estado, setEstado] = useState<EstadoConexion>('reconectando')

  useEffect(() => {
    const conexion = new HubConnectionBuilder()
      .withUrl(url('/hub/planta'), { withCredentials: true })
      .withAutomaticReconnect([0, 1000, 3000, 5000, 10000, 15000])
      .configureLogging(LogLevel.Warning)
      .build()

    conexion.on('cambio', (c: Cambio) => {
      if (c.cabina) void cliente.invalidateQueries({ queryKey: claves.carro(c.cabina) })
      void cliente.invalidateQueries({ queryKey: ['cola'] })
      void cliente.invalidateQueries({ queryKey: ['carros'] })
      void cliente.invalidateQueries({ queryKey: ['llamados'] })
      void cliente.invalidateQueries({ queryKey: ['secuencia'] })
      void cliente.invalidateQueries({ queryKey: ['secuencial'] })
      void cliente.invalidateQueries({ queryKey: ['tablero'] })
      void cliente.invalidateQueries({ queryKey: ['actividad'] })
      if (c.tipo.startsWith('admin.catalogo')) {
        void cliente.invalidateQueries({ queryKey: ['catalogos'] })
        void cliente.invalidateQueries({ queryKey: ['reglas'] })
      }
      if (c.tipo.startsWith('admin.')) void cliente.invalidateQueries({ queryKey: ['admin'] })
    })
    // Administración cerró esta sesión (celular perdido, cuenta desactivada, clave restablecida): vuelve al ingreso.
    conexion.on('sesionCerrada', (m: { cierre: string }) => {
      marcarCierreRemoto(m.cierre)
      void cliente.invalidateQueries({ queryKey: ['sesion'] })
    })
    conexion.onreconnecting(() => setEstado('reconectando'))
    conexion.onreconnected(() => {
      setEstado('en-linea')
      void cliente.invalidateQueries() // lo que pasó mientras no había conexión
    })
    let vivo = true
    // La reconexión automática se rinde a los ~30 s. En la planta la red puede caer más tiempo:
    // se sigue intentando cada 5 s mientras la pantalla esté abierta.
    conexion.onclose(() => {
      setEstado('sin-conexion')
      if (vivo) setTimeout(() => { if (vivo) void iniciar() }, 5000)
    })

    const iniciar = async () => {
      try {
        await conexion.start()
        if (vivo) {
          setEstado('en-linea')
          void cliente.invalidateQueries()
        }
      } catch {
        if (vivo && conexion.state === HubConnectionState.Disconnected) {
          setEstado('sin-conexion')
          setTimeout(() => { if (vivo) void iniciar() }, 5000)
        }
      }
    }
    void iniciar()
    return () => { vivo = false; void conexion.stop() }
  }, [cliente])

  return estado
}
