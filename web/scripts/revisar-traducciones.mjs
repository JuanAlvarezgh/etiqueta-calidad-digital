// Revisa las traducciones antes de publicar:
//  1. todos los idiomas tienen las mismas claves (los plurales se comparan por su raíz: el coreano no tiene «_one»);
//  2. cada traducción usa las mismas variables {{x}} y las mismas etiquetas <b> que el español;
//  3. toda clave escrita en el código existe en español;
//  4. los catálogos traducidos no traen valores vacíos.
// Uso: npm run traducciones
import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join } from 'node:path'

const raiz = new URL('../src/', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')
const leer = (archivo) => JSON.parse(readFileSync(join(raiz, 'i18n', archivo), 'utf8'))
const IDIOMAS = ['es', 'pt', 'en', 'ko', 'fr']
const PLURAL = /_(zero|one|two|few|many|other)$/

function aplanar(objeto, prefijo = '', salida = {}) {
  for (const [k, v] of Object.entries(objeto)) {
    const clave = prefijo ? `${prefijo}.${k}` : k
    if (v && typeof v === 'object') aplanar(v, clave, salida)
    else salida[clave] = String(v)
  }
  return salida
}

const textos = Object.fromEntries(IDIOMAS.map((i) => [i, aplanar(leer(`${i}.json`))]))
const raices = (t) => new Set(Object.keys(t).map((k) => k.replace(PLURAL, '')))
const variables = (s) => new Set([...s.matchAll(/\{\{\s*(\w+)/g)].map((m) => m[1]).filter((v) => v !== 'count'))
const etiquetas = (s) => [...s.matchAll(/<\/?(\w+)>/g)].map((m) => m[0]).sort().join('')
const errores = []

// 1 y 2
const base = raices(textos.es)
for (const idioma of IDIOMAS.slice(1)) {
  const propias = raices(textos[idioma])
  for (const k of base) if (!propias.has(k)) errores.push(`${idioma}: falta «${k}»`)
  for (const k of propias) if (!base.has(k)) errores.push(`${idioma}: sobra «${k}»`)
  for (const [k, v] of Object.entries(textos[idioma])) {
    const original = textos.es[k] ?? textos.es[k.replace(PLURAL, '_other')] ?? textos.es[k.replace(PLURAL, '')]
    if (original == null) continue
    const a = variables(original), b = variables(v)
    const faltan = [...a].filter((x) => !b.has(x)), sobran = [...b].filter((x) => !a.has(x))
    if (faltan.length || sobran.length) errores.push(`${idioma}: «${k}» variables distintas (faltan ${faltan.join(',') || '—'}; sobran ${sobran.join(',') || '—'})`)
    if (etiquetas(original) !== etiquetas(v)) errores.push(`${idioma}: «${k}» etiquetas distintas`)
    if (!v.trim()) errores.push(`${idioma}: «${k}» vacía`)
  }
}

// 3
function archivos(dir) {
  return readdirSync(dir).flatMap((n) => {
    const ruta = join(dir, n)
    return statSync(ruta).isDirectory() ? archivos(ruta) : /\.(tsx?|mjs)$/.test(n) ? [ruta] : []
  })
}
const usadas = new Set()
for (const archivo of archivos(raiz)) {
  const codigo = readFileSync(archivo, 'utf8')
  for (const m of codigo.matchAll(/\bt\(\s*'([\w.]+)'|i18nKey="([\w.]+)"|i18n\.t\(\s*'([\w.]+)'/g)) usadas.add(m[1] ?? m[2] ?? m[3])
}
for (const k of usadas) if (!base.has(k)) errores.push(`código: la clave «${k}» no existe en es.json`)

// 4
for (const idioma of IDIOMAS.slice(1)) {
  for (const [k, v] of Object.entries(leer(`catalogo.${idioma}.json`))) if (!String(v).trim()) errores.push(`catálogo ${idioma}: «${k}» vacío`)
}
const catalogos = IDIOMAS.slice(1).map((i) => [i, new Set(Object.keys(leer(`catalogo.${i}.json`)))])
const todas = new Set(catalogos.flatMap(([, s]) => [...s]))
for (const [idioma, claves] of catalogos) for (const k of todas) if (!claves.has(k)) errores.push(`catálogo ${idioma}: falta «${k}»`)

if (errores.length) {
  console.error(errores.join('\n'))
  console.error(`\n${errores.length} problemas en las traducciones.`)
  process.exit(1)
}
console.log(`Traducciones en orden: ${base.size} textos, ${usadas.size} claves usadas en el código, ${todas.size} valores de catálogo.`)
