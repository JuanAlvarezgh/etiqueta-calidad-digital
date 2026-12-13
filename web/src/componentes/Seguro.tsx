import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { PedidoSeguro } from './seguroPedido'

// En el celular un toque de más (el pulgar, la pantalla con guantes) puede sellar o rechazar sin querer.
// Ahí las acciones que firman piden «¿Seguro?» y el botón de confirmar se habilita a los 1,5 segundos:
// un doble toque nunca alcanza a confirmar y la espera no frena la línea. En el PC, con mouse, va directo.
// La cuenta va en medios segundos: 3 medios = 1,5 s.
const MEDIOS_SEGUNDOS = 3

export function HojaSeguro({ pedido, alCerrar }: { pedido: PedidoSeguro | null; alCerrar: () => void }) {
  if (!pedido) return null
  return <Hoja {...pedido} alCerrar={alCerrar} />
}

function Hoja({ detalle, boton, peligro, accion, alCerrar }: PedidoSeguro & { alCerrar: () => void }) {
  const { t, i18n } = useTranslation()
  const [medios, setMedios] = useState(MEDIOS_SEGUNDOS)
  const faltan = medios
  const cancelar = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    cancelar.current?.focus()
    const reloj = setInterval(() => setMedios((f) => Math.max(0, f - 1)), 500)
    const tecla = (e: KeyboardEvent) => { if (e.key === 'Escape') alCerrar() }
    window.addEventListener('keydown', tecla)
    return () => { clearInterval(reloj); window.removeEventListener('keydown', tecla) }
  }, [alCerrar])
  return (
    <div className="fixed inset-0 z-50 flex items-end bg-negro/50" onClick={alCerrar}>
      <div role="alertdialog" aria-modal="true" aria-labelledby="titulo-seguro" aria-describedby="detalle-seguro"
        className="flex w-full flex-col gap-3 bg-blanco p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))]" onClick={(e) => e.stopPropagation()}>
        <h2 id="titulo-seguro" className="text-[22px] font-extrabold">{t('comun.seguro')}</h2>
        <div id="detalle-seguro" className="text-[17px]">{detalle}</div>
        <button className={`btn btn-grande w-full ${peligro ? 'btn-peligro' : 'btn-ok'}`} disabled={faltan > 0}
          onClick={() => { alCerrar(); accion() }}>
          {faltan > 0 ? t('comun.esperaSegundos', { s: (faltan / 2).toLocaleString(i18n.language, { maximumFractionDigits: 1 }) }) : boton}
        </button>
        <button ref={cancelar} className="btn w-full" onClick={alCerrar}>{t('comun.cancelar')}</button>
      </div>
    </div>
  )
}
