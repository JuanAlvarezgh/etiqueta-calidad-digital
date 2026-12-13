import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { vibrarConfirmacion } from '@/nativo/sentidos'
import { Contexto } from './destelloContexto'

// Confirmación que se ve de lejos y con guantes: un destello verde de pantalla completa de 600 ms.
// En la planta hay mucho ruido: el sonido no sirve como confirmación. Donde la persona tiene que leer
// qué pasó (base rodante), el destello dura más y se cierra al tocarlo.

export function ProveedorDestello({ children }: { children: ReactNode }) {
  const [visible, setVisible] = useState<{ titulo: string; detalle?: string; largo: boolean } | null>(null)
  const temporizador = useRef<number | undefined>(undefined)

  const mostrar = useCallback((titulo: string, detalle?: string, ms = 600) => {
    window.clearTimeout(temporizador.current)
    vibrarConfirmacion()
    setVisible({ titulo, detalle, largo: ms > 600 })
    temporizador.current = window.setTimeout(() => setVisible(null), ms)
  }, [])
  const cerrar = () => { window.clearTimeout(temporizador.current); setVisible(null) }

  useEffect(() => () => window.clearTimeout(temporizador.current), [])

  return (
    <Contexto.Provider value={{ mostrar }}>
      {children}
      {visible && (
        <div role="status" onClick={visible.largo ? cerrar : undefined}
          className={`${visible.largo ? 'cursor-pointer' : 'pointer-events-none'} fixed inset-0 z-50 grid place-items-center bg-verde p-6 text-center text-blanco`}>
          <div>
            <div className="text-[32px] leading-tight font-extrabold">{visible.titulo}</div>
            {visible.detalle && <div className="mt-2 text-lg font-bold">{visible.detalle}</div>}
          </div>
        </div>
      )}
    </Contexto.Provider>
  )
}

// «Deshacer» durante 60 segundos después de sellar, por si se tocó el defecto equivocado.
export function Deshacer({ hasta, alDeshacer, ocupado }: { hasta: number; alDeshacer: () => void; ocupado?: boolean }) {
  const { t } = useTranslation()
  const [ahora, setAhora] = useState(() => Date.now())
  useEffect(() => {
    const intervalo = window.setInterval(() => setAhora(Date.now()), 1000)
    return () => window.clearInterval(intervalo)
  }, [])
  const restan = Math.max(0, Math.ceil((hasta - ahora) / 1000))
  if (restan === 0) return null
  return (
    <button className="btn w-full" onClick={alDeshacer} disabled={ocupado}>
      {t('recuperador.deshacer', { s: restan })}
    </button>
  )
}
