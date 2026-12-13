import { v7 as uuidv7 } from 'uuid'

// Identificador estable del equipo, para saber desde dónde se firmó. Si el navegador
// no deja guardar (ventana privada), se genera uno por visita.
export function idDispositivo(): string {
  try {
    let id = localStorage.getItem('dispositivo')
    if (!id) {
      id = uuidv7()
      localStorage.setItem('dispositivo', id)
    }
    return id
  } catch {
    return uuidv7()
  }
}

export function guardarLocal(clave: string, valor: string) {
  try { localStorage.setItem(clave, valor) } catch { /* sin almacenamiento: no pasa nada */ }
}

export function leerLocal(clave: string): string | null {
  try { return localStorage.getItem(clave) } catch { return null }
}
