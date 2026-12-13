// Recuerda en esta pestaña qué carros escaneó la persona y cuándo. Solo sirve para guiar la pantalla
// («escanee antes de sellar»): la regla de verdad la aplica el servidor con sus propios registros.
const CLAVE = 'escaneos'

function leer(): Record<string, number> {
  try { return JSON.parse(sessionStorage.getItem(CLAVE) ?? '{}') as Record<string, number> } catch { return {} }
}

export function marcarEscaneo(cabina: string) {
  try { sessionStorage.setItem(CLAVE, JSON.stringify({ ...leer(), [cabina]: Date.now() })) } catch { /* sin almacenamiento */ }
}

export function escaneadoHace(cabina: string, minutos = 30): boolean {
  const t = leer()[cabina]
  return t !== undefined && Date.now() - t <= minutos * 60_000
}
