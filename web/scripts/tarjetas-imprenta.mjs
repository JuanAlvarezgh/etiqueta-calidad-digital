// Archivos para la imprenta a partir de documentos/tarjetas-qr.html (correr antes scripts/tarjetas-qr.mjs):
//   documentos/tarjetas/tarjetas-imprenta.pdf  una tarjeta por página de 85,5 × 54 mm
//   documentos/tarjetas/T-0901.png …           cada tarjeta a 300 ppp (1010 × 638 px)
import { mkdirSync } from 'node:fs'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { chromium } from 'playwright'

const docs = fileURLToPath(new URL('../../documentos/', import.meta.url))
const salida = `${docs}tarjetas/`
mkdirSync(salida, { recursive: true })
const pagina = `${pathToFileURL(`${docs}tarjetas-qr.html`).href}?imprenta`

const nav = await chromium.launch({ channel: 'msedge' })
// 300 ppp: 85,5 mm son 1010 px; en CSS 1 mm = 3,78 px, así que la escala es 300 / 96.
const p = await (await nav.newContext({ deviceScaleFactor: 300 / 96, viewport: { width: 330, height: 210 } })).newPage()
await p.goto(pagina)
await p.pdf({ path: `${salida}tarjetas-imprenta.pdf`, preferCSSPageSize: true, printBackground: true, margin: { top: 0, right: 0, bottom: 0, left: 0 } })
const tarjetas = p.locator('.tarjeta')
for (let i = 0; i < await tarjetas.count(); i++) {
  const numero = (await tarjetas.nth(i).getAttribute('aria-label')).replace('Tarjeta ', '')
  await tarjetas.nth(i).screenshot({ path: `${salida}${numero}.png` })
}
await nav.close()
console.log("PDF y PNG en documentos/tarjetas/")
