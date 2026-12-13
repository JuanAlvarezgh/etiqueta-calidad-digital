import { modeloDeVersion } from '@/catalogo'

// Una fila de la hoja del secuencial como se pegó, ya leída y revisada.
export interface Fila { n: number; prefijo: string; lote: string; destino: string; version: string; cantidad: number; modelo: string | null; error: string | null }

const CODIGO = /^[A-Z0-9]{1,6}$/
const LOTE = /^[A-Z0-9]{1,10}$/
const DESTINO = /^[A-Z]{2,6}$/

// Lee lo que se pega desde Excel (columnas separadas por tabulador), un CSV (coma o punto y coma) o lo escrito a mano
// con espacios: «AOM 247 MEX KWID MY26 6A 4». Con espacios, la versión es todo lo que va entre el destino y la cantidad.
// Columnas: prefijo, lote, destino, versión, cantidad. Lo que venga después (la columna «suma» de la hoja) se ignora.
export function leerFilas(texto: string): Fila[] {
  const filas: Fila[] = []
  texto.split(/\r?\n/).map((l) => l.trim()).filter(Boolean).forEach((linea, i) => {
    let partes: string[]
    if (linea.includes('\t')) partes = linea.split('\t')
    else if (linea.includes(';')) partes = linea.split(';')
    else if (linea.split(',').length >= 5) partes = linea.split(',')
    else {
      const t = linea.split(/\s+/)
      const ultimo = t.length - 1
      partes = t.length >= 5 ? [t[0], t[1], t[2], t.slice(3, ultimo).join(' '), t[ultimo]] : t
    }
    const [prefijo = '', lote = '', destino = '', version = '', cantidadTexto = ''] = partes.map((p) => p.trim().toUpperCase().replace(/\s+/g, ' '))
    const cantidad = Number(cantidadTexto)
    // La primera línea puede ser el encabezado de la hoja («Prefijo  Lote  Destino  Versión  Cant»).
    if (i === 0 && Number.isNaN(cantidad)) return
    const error = !CODIGO.test(prefijo) ? 'prefijo' : !LOTE.test(lote) ? 'lote' : !DESTINO.test(destino) ? 'destino'
      : !version || version.length > 30 ? 'version' : !Number.isInteger(cantidad) || cantidad < 1 || cantidad > 20 ? 'cantidad' : null
    filas.push({ n: filas.length + 1, prefijo, lote, destino, version, cantidad, modelo: modeloDeVersion(version), error })
  })
  // Un lote dos veces en la misma hoja es un error de copia.
  const vistos = new Set<string>()
  for (const f of filas) {
    const clave = `${f.prefijo} ${f.lote}`
    if (!f.error && vistos.has(clave)) f.error = 'repetido'
    vistos.add(clave)
  }
  return filas
}
