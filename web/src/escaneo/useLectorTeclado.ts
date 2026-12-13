import { useEffect, useLayoutEffect, useRef } from 'react'
import { numeroTarjeta } from './numeroTarjeta'

// Lector 2D USB que emula teclado. Se distingue de una persona por la velocidad: el lector escribe
// cada carácter con milisegundos de diferencia y termina con Enter.
export function useLectorTeclado(alLeer: (tarjeta: string) => void, activo = true) {
  const alLeerRef = useRef(alLeer)
  useLayoutEffect(() => { alLeerRef.current = alLeer })

  useEffect(() => {
    if (!activo) return
    let buffer = ''
    let ultimo = 0
    const alTeclear = (e: KeyboardEvent) => {
      // La hora en que llegó la tecla, no la hora en que se atiende: si la página está ocupada un instante
      // (la lista se refresca en vivo), las teclas esperan en fila y el escaneo no se debe partir en dos.
      const ahora = e.timeStamp || performance.now()
      if (ahora - ultimo > 50) buffer = ''
      ultimo = ahora
      if (e.key === 'Enter') {
        const tarjeta = buffer.length >= 5 ? numeroTarjeta(buffer) : null
        buffer = ''
        if (tarjeta) {
          e.preventDefault()
          alLeerRef.current(tarjeta)
        }
        return
      }
      if (e.key.length === 1) buffer += e.key
    }
    window.addEventListener('keydown', alTeclear, true)
    return () => window.removeEventListener('keydown', alTeclear, true)
  }, [activo])
}
