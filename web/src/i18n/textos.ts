import i18n from './index'

const LOCALES: Record<string, string> = { es: 'es-CO', pt: 'pt-BR', ko: 'ko-KR', en: 'en-US', fr: 'fr-FR' }
export const localeActual = () => LOCALES[i18n.language] ?? 'es-CO'

// Las fechas salen en el formato del idioma de la persona, pero siempre en la zona de la planta.
export function fecha(valor: string | Date, opciones: Intl.DateTimeFormatOptions): string {
  return new Intl.DateTimeFormat(localeActual(), { timeZone: 'America/Bogota', ...opciones })
    .format(typeof valor === 'string' ? new Date(valor) : valor)
}

// Números para leer de lejos: enteros tal cual y, si hace falta, un decimal con la coma o el punto del idioma.
export function numero(valor: number | string | null | undefined, decimales = 1): string {
  if (valor == null || valor === '') return ''
  const n = typeof valor === 'string' ? Number(valor) : valor
  if (Number.isNaN(n)) return String(valor)
  return n.toLocaleString(localeActual(), { maximumFractionDigits: decimales })
}

// ---------------------------------------------------------------- Catálogos

const CATALOGO = { ns: 'cat', keySeparator: false, nsSeparator: false } as const

// Textos que la planta arma con un número o una letra: «puesto 3», «cabina de pintura 2».
const PATRONES: [RegExp, string][] = [
  [/^puesto (\d+) de (\d+)$/, 'patron.puestoDe'],
  [/^punto (\d+) de (\d+)$/, 'patron.puntoDe'],
  [/^puesto (\S+)$/, 'patron.puesto'],
  [/^cabina de pintura (\S+)$/, 'patron.cabinaPintura'],
  [/^secuencia (\S+)$/, 'patron.secuencia'],
]

// Traduce un valor de catálogo guardado en español. Si es un compuesto («pista de prueba: ruido»,
// «proyección de soldadura · LDER 2B») traduce cada parte; lo que no está en el catálogo queda tal cual.
export function tc(valor: string | null | undefined): string {
  if (!valor) return ''
  if (i18n.language === 'es') return valor
  if (i18n.exists(valor, CATALOGO)) return i18n.t(valor, CATALOGO)
  for (const [patron, clave] of PATRONES) {
    const m = valor.match(patron)
    if (m) return i18n.t(clave, { x: m[1], y: m[2] })
  }
  for (const separador of [': ', ' · ', '; ', ', ']) {
    if (valor.includes(separador)) return valor.split(separador).map(tc).join(separador)
  }
  return valor
}

// ---------------------------------------------------------------- Mensajes del servidor

// El servidor manda cada mensaje con un código y sus datos, además del texto en español.
export interface MensajeApi { codigo: string; texto: string; datos?: Record<string, string> | null }

// Datos que vienen como identificador o como valor de catálogo y se muestran en el idioma de la persona.
const TRADUCIR: Record<string, (v: string) => string> = {
  recuadro: (v) => i18n.t(`recuadros.${v}`),
  base: (v) => i18n.t(`bases.${v}`),
  rol: (v) => i18n.t(`roles.${v}`),
  como: (v) => i18n.t(`servidor.como.${v}`),
  motivo: (v) => i18n.t(`servidor.motivoRepeticion.${v}`),
  sistema: tc,
  problema: tc,
  puesto: tc,
  donde: tc,
  modelo: tc,
}
const DECIMALES = new Set(['normal', 'costumbre', 'esperado'])

export function textoDe(m: MensajeApi | null | undefined): string {
  if (!m) return ''
  const datos: Record<string, unknown> = {}
  for (const [k, v] of Object.entries(m.datos ?? {})) datos[k] = TRADUCIR[k]?.(v) ?? (DECIMALES.has(k) ? numero(v) : v)
  if (m.datos?.cantidad != null) datos.count = Number(m.datos.cantidad)
  return i18n.t(`servidor.${m.codigo}`, { ...datos, defaultValue: m.texto })
}
