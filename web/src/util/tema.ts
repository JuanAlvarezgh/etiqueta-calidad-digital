import { useSyncExternalStore } from 'react'
import { guardarLocal, leerLocal } from '@/util/dispositivo'

// Dos temas: «señal clara» (por defecto) y «noche de línea», de alto contraste para pantallas grandes o poca luz.
// Nunca cambia solo: la persona lo elige y queda guardado en ese equipo.
export type Tema = 'clara' | 'noche'

const oyentes = new Set<() => void>()
const leer = (): Tema => (leerLocal('tema') === 'noche' ? 'noche' : 'clara')

function aplicar(tema: Tema) {
  if (tema === 'noche') document.documentElement.dataset.tema = 'noche'
  else delete document.documentElement.dataset.tema
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', tema === 'noche' ? '#121415' : '#ffffff')
}

// Se llama al arrancar, antes de pintar, para que la pantalla no parpadee del claro al oscuro.
export function aplicarTemaGuardado() { aplicar(leer()) }

export function cambiarTema(tema: Tema) {
  guardarLocal('tema', tema)
  aplicar(tema)
  oyentes.forEach((o) => o())
}

export function useTema(): [Tema, (t: Tema) => void] {
  const tema = useSyncExternalStore((o) => { oyentes.add(o); return () => oyentes.delete(o) }, leer, () => 'clara' as Tema)
  return [tema, cambiarTema]
}
