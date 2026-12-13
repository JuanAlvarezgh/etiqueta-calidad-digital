import type { Carro, Defecto, EstadoDefecto, Lote } from '@/api/consultas'
import { pieza } from '@/catalogo'
import i18n from '@/i18n'
import { tc } from '@/i18n/textos'

export const nombreUbicacion = (u: Carro['ubicacion']) => i18n.t(`ubicaciones.${u}`)

export const nombreBase = (b: string | null | undefined) => (b ? i18n.t(`bases.${b}`) : '')

export const nombreDefecto = (d: Pick<Defecto, 'pieza' | 'celda' | 'sistema' | 'problema'>) =>
  d.sistema ? `${tc(d.sistema)} · ${tc(d.problema)}` : `${[d.pieza, d.celda].filter(Boolean).join(' ')} · ${tc(d.problema)}`

export const nombrePieza = (codigo?: string | null) => {
  const p = pieza(codigo)
  return p ? `${p.codigo} · ${tc(p.nombre)}` : codigo ?? ''
}

// «AOM 247 · 2 de 4»: el lote del secuencial y la posición del carro en él.
export const nombreLote = (l: Pick<Lote, 'prefijo' | 'numero' | 'posicion' | 'cantidad'> | null | undefined) =>
  l ? i18n.t('carro.lote', { prefijo: l.prefijo, numero: l.numero, posicion: l.posicion, cantidad: l.cantidad }) : ''

export const esAbierto = (e: EstadoDefecto) => e === 'Reportado' || e === 'Pendiente' || e === 'Recuperado'
