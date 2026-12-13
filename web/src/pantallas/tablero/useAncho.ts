import { useEffect, useState } from 'react'

// Ancho real del contenedor: las gráficas se dibujan a su tamaño, así la letra no crece con la pantalla.
export function useAncho(inicial = 560) {
  const [elemento, setElemento] = useState<HTMLElement | null>(null)
  const [ancho, setAncho] = useState(inicial)
  useEffect(() => {
    if (!elemento) return
    const observador = new ResizeObserver(([e]) => setAncho(Math.max(280, Math.round(e.contentRect.width))))
    observador.observe(elemento)
    return () => observador.disconnect()
  }, [elemento])
  return [setElemento, ancho] as const
}
