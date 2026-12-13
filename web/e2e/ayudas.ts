import { readFileSync } from 'node:fs'
import { expect, request, type APIRequestContext, type Browser, type Page } from '@playwright/test'

// La contraseña de las cuentas de prueba la genera el sembrador en un archivo que no va al repositorio.
function leerClave(): string {
  if (process.env.CLAVE_PRUEBAS) return process.env.CLAVE_PRUEBAS
  const doc = readFileSync(new URL('../../documentos/usuarios-prueba.md', import.meta.url), 'utf8')
  const m = doc.match(/`([a-z0-9]+)`/)
  if (!m) throw new Error('No se encontró la contraseña de prueba: corra el sembrador.')
  return m[1]
}

export const CLAVE = leerClave()
const URL_BASE = process.env.URL_PRUEBAS ?? 'http://localhost:5080'

// Textos de la app en cada idioma, para comprobar las pantallas traducidas.
export const textos = (idioma: string) =>
  JSON.parse(readFileSync(new URL(`../src/i18n/${idioma}.json`, import.meta.url), 'utf8')) as Record<string, Record<string, unknown>>

// Entra por la pantalla de ingreso, como lo hace la persona al inicio del turno.
export async function entrar(browser: Browser, usuario: string, { idioma = 'es', celular = false } = {}): Promise<Page> {
  const contexto = await browser.newContext(celular
    ? { viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true }
    : { viewport: { width: 1200, height: 900 } })
  const pagina = await contexto.newPage()
  await pagina.goto('/')
  await pagina.locator('#usuario').fill(usuario)
  await pagina.locator('#contrasena').fill(CLAVE)
  await pagina.locator('#idioma').selectOption(idioma)
  await pagina.locator('button[type=submit]').click()
  await pagina.waitForURL((u) => u.pathname !== '/')
  return pagina
}

// Escribe el número de la tarjeta como último recurso del escáner (sin cámara ni NFC en la prueba).
export async function escanear(pagina: Page, tarjeta: string) {
  await pagina.getByPlaceholder('T-0457').fill(tarjeta)
  await pagina.locator('form').filter({ has: pagina.getByPlaceholder('T-0457') }).locator('button').click()
}

// Cliente de la API con la sesión de una persona, para preparar datos sin pasar por la pantalla.
export async function api(usuario: string): Promise<APIRequestContext> {
  const cliente = await request.newContext({ baseURL: URL_BASE, extraHTTPHeaders: { 'X-Etiqueta': '1' } })
  const r = await cliente.post('/api/sesion', { data: { usuario, contrasena: CLAVE, idioma: 'es', dispositivo: 'pruebas-e2e' } })
  expect(r.ok(), `no pudo entrar ${usuario}`).toBeTruthy()
  return cliente
}

export const nuevoEvento = () => crypto.randomUUID()

// Una tarjeta libre del buzón. Solo lee: no deja rastro en ningún carro.
// Quien la pide va a asignarla en base rodante: se asegura que haya carros por asignar hoy.
export async function tarjetaLibre(cliente: APIRequestContext): Promise<string> {
  await asegurarCarrosDeHoy()
  for (let n = 1; n <= 800; n++) {
    const numero = `T-${String(n).padStart(4, '0')}`
    const r = await cliente.get(`/api/tarjetas/${numero}`)
    if (r.ok() && (await r.json()).estado === 'Libre') return numero
  }
  throw new Error('No hay tarjetas libres en el buzón.')
}

// Varias tarjetas libres del buzón. Las impresas (T-09xx) quedan para la demostración en físico.
export async function tarjetasLibres(cliente: APIRequestContext, cuantas: number): Promise<string[]> {
  await asegurarCarrosDeHoy()
  const libres: string[] = []
  for (let n = 1; n <= 800 && libres.length < cuantas; n++) {
    const numero = `T-${String(n).padStart(4, '0')}`
    const r = await cliente.get(`/api/tarjetas/${numero}`)
    if (r.ok() && (await r.json()).estado === 'Libre') libres.push(numero)
  }
  if (libres.length < cuantas) throw new Error('No hay tarjetas libres en el buzón.')
  return libres
}

// El día de la planta (AAAA-MM-DD) y otro día corrido desde hoy.
export const hoyPlanta = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Bogota' }).format(new Date())
export function diaMas(dias: number): string {
  const d = new Date(`${hoyPlanta()}T12:00:00Z`)
  d.setUTCDate(d.getUTCDate() + dias)
  return d.toISOString().slice(0, 10)
}

// Base rodante asigna en el secuencial de hoy: si no quedan carros por asignar, se carga un secuencial de prueba.
let carrosDeHoy: Promise<void> | null = null
export function asegurarCarrosDeHoy(minimo = 40): Promise<void> {
  carrosDeHoy ??= (async () => {
    const supervisor = await api('supervision.turno')
    const fecha = hoyPlanta()
    const s = await (await supervisor.get(`/api/secuencia/turno?fecha=${fecha}`)).json() as { haySecuencial: boolean; carros: { estado: string }[] }
    const pendientes = s.haySecuencial ? s.carros.filter((c) => c.estado === 'Pendiente').length : 0
    if (pendientes >= minimo) return
    const base = String(Date.now()).slice(-7)
    const filas = Array.from({ length: Math.ceil(minimo / 4) }, (_, i) => ({ prefijo: 'E2E', lote: `${base}${i}`, destino: 'COL', version: 'LOGAN', cantidad: 4 }))
    const r = await supervisor.post('/api/secuencial', { data: { eventoId: nuevoEvento(), fecha, turno: 'A', filas } })
    expect(r.ok(), await r.text()).toBeTruthy()
  })()
  return carrosDeHoy
}

// Lector USB de la tableta: escribe el código muy rápido y termina con Enter (así lo distingue la app de una persona).
export async function lectorUsb(pagina: Page, texto: string) {
  await pagina.keyboard.type(texto, { delay: 5 })
  await pagina.keyboard.press('Enter')
}
