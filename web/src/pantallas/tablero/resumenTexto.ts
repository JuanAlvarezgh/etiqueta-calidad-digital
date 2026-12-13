import type { TFunction } from 'i18next'
import type { ResumenTurno } from '@/api/consultas'
import { nombreBase } from '@/componentes/formato'
import { numero, tc } from '@/i18n/textos'

// Resumen del turno para la reunión de cambio de turno. Sin IA: frases armadas con los números del turno.
// Se imprime o se copia como texto para mandarlo por el canal de la planta.
export function parrafos(r: ResumenTurno, t: TFunction): string[] {
  const lista = (xs: { base: string; cantidad: number }[]) => xs.map((x) => `${nombreBase(x.base)} ${x.cantidad}`).join(', ')
  const pct = r.certificados ? numero((100 * r.certificadosSinDefectos) / r.certificados) : '0'
  const salida = [
    t('resumen.produccion', { planeados: r.planeados, asignados: r.asignados, certificados: r.certificados, sinDefectos: r.certificadosSinDefectos, pct }),
    r.defectos
      ? t('resumen.defectos', { count: r.defectos, porBase: lista(r.porBase) })
      : t('resumen.sinDefectos'),
  ]
  if (r.repetidos.length)
    salida.push(t('resumen.repetidos', {
      lista: r.repetidos.map((p, i) => `${i + 1}) ${tc(p.problema)} · ${tc(p.donde)} (${nombreBase(p.base)}): ${p.cantidad}`).join('; '),
    }))
  salida.push(r.minutosRecuperacion == null
    ? t('resumen.sinRecuperaciones')
    : t('resumen.tiempos', { recuperacion: numero(r.minutosRecuperacion), validacion: r.minutosValidacion == null ? '—' : numero(r.minutosValidacion) }))
  const pendientes = r.pendientesAlCierre.reduce((s, p) => s + p.cantidad, 0)
  salida.push(pendientes
    ? t(r.enCurso ? 'resumen.pendientesAhora' : 'resumen.pendientes', { count: pendientes, porBase: lista(r.pendientesAlCierre) })
    : t('resumen.sinPendientes'))
  salida.push(t('resumen.controlesYLlamados', {
    nok: r.nokControles, llamados: r.llamados, atendidos: r.llamadosAtendidos,
    espera: r.minutosEsperaLlamado == null ? '—' : numero(r.minutosEsperaLlamado),
  }))
  salida.push(t('resumen.tarjetas', { tarjetas: r.tarjetasLibres, perdidas: r.posiblesPerdidas }))
  return salida
}
