import { useEffect, useState } from 'react'

// La planta vive en America/Bogota. Las horas se muestran siempre en esa zona,
// aunque el celular tenga otra configurada.
const formato = new Intl.DateTimeFormat('es-CO', {
  timeZone: 'America/Bogota',
  hour: 'numeric',
  minute: '2-digit',
  hourCycle: 'h23',
})

export function horaPlanta(fecha: Date | string | null | undefined): string {
  if (!fecha) return ''
  return formato.format(typeof fecha === 'string' ? new Date(fecha) : fecha)
}

// La fecha de la planta (AAAA-MM-DD) de un instante: el día del secuencial, aunque el celular esté en otra zona.
const formatoFecha = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Bogota', year: 'numeric', month: '2-digit', day: '2-digit' })
export const fechaPlanta = (instante: Date = new Date()) => formatoFecha.format(instante)

export function sumarDias(fecha: string, dias: number): string {
  const d = new Date(`${fecha}T12:00:00Z`)
  d.setUTCDate(d.getUTCDate() + dias)
  return d.toISOString().slice(0, 10)
}

// Hora actual que se actualiza sola, para textos como «Son las 18:55».
export function useAhora(cadaMs = 30_000): Date {
  const [ahora, setAhora] = useState(() => new Date())
  useEffect(() => {
    const t = window.setInterval(() => setAhora(new Date()), cadaMs)
    return () => window.clearInterval(t)
  }, [cadaMs])
  return ahora
}
