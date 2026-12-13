import { Check } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { CUADRICULA, PIEZAS } from '@/catalogo'
import { tc } from '@/i18n/textos'
import { url } from '@/nativo/plataforma'

// El protagonista de la app: el mismo dibujo de piezas de la hoja. Se toca la pieza y se pone roja.
// Las marcas muestran cuántos defectos abiertos tiene cada pieza (rojo, con el número) y, si ya no le queda
// ninguno abierto, los que se validaron (verde, con un chulo: el color nunca va solo).
export function MapaPiezas({ seleccionada, marcas = [], validadas = [], alTocar, className = '' }: {
  seleccionada?: string | null
  marcas?: (string | null | undefined)[]
  validadas?: (string | null | undefined)[]
  alTocar?: (codigo: string) => void
  className?: string
}) {
  const { t } = useTranslation()
  return (
    <div className={`relative mx-auto aspect-[500/824] w-full max-w-[340px] bg-blanco ${className}`}>
      <img src={url('/api/recursos/dibujo-piezas')} alt={t('mapa.dibujo')} className="block h-full w-full select-none" draggable={false} />
      {PIEZAS.map((p) => {
        const sel = seleccionada === p.codigo
        const n = marcas.filter((m) => m === p.codigo).length
        const v = validadas.filter((m) => m === p.codigo).length
        const estilo = { left: `${p.x}%`, top: `${p.y}%`, width: `${p.w}%`, height: `${p.h}%` }
        const clase = `absolute border-2 ${sel ? 'border-rojo bg-rojo/40' : 'border-transparent'} ${alTocar ? 'hover:border-negro hover:bg-amarillo/20' : ''}`
        return (
          <div key={p.codigo}>
            {alTocar
              ? <button type="button" className={clase} style={estilo} onClick={() => alTocar(p.codigo)}
                  aria-label={`${p.codigo} · ${tc(p.nombre)}`} aria-pressed={sel} title={`${p.codigo} · ${tc(p.nombre)}`} />
              : <span className={clase} style={estilo} />}
            {n > 0 && (
              <span className="pointer-events-none absolute grid h-6 min-w-6 -translate-x-1/2 -translate-y-1/2 place-items-center bg-rojo px-1.5 text-xs font-extrabold text-blanco"
                style={{ left: `${p.x + p.w / 2}%`, top: `${p.y + p.h / 2}%` }}>{n}</span>
            )}
            {n === 0 && v > 0 && (
              <span className="pointer-events-none absolute flex h-6 min-w-6 -translate-x-1/2 -translate-y-1/2 items-center justify-center gap-0.5 bg-verde px-1 text-xs font-extrabold text-blanco"
                style={{ left: `${p.x + p.w / 2}%`, top: `${p.y + p.h / 2}%` }}><Check size={14} strokeWidth={3} aria-hidden />{v > 1 ? v : ''}</span>
            )}
          </div>
        )
      })}
    </div>
  )
}

// Qué significa cada marca del dibujo. Solo se muestra si hay alguna marca.
export function LeyendaMapa() {
  const { t } = useTranslation()
  return (
    <p className="flex flex-wrap items-center justify-center gap-x-4 gap-y-1 text-[13px] text-g600">
      <span className="flex items-center gap-1.5"><span className="grid h-5 min-w-5 place-items-center bg-rojo px-1 text-[11px] font-extrabold text-blanco">1</span>{t('mapa.abierto')}</span>
      <span className="flex items-center gap-1.5"><span className="grid h-5 min-w-5 place-items-center bg-verde text-blanco"><Check size={13} strokeWidth={3} aria-hidden /></span>{t('mapa.validado')}</span>
    </p>
  )
}

export function Cuadricula({ seleccionada, alElegir }: { seleccionada?: string | null; alElegir: (celda: string) => void }) {
  const columnas = [...CUADRICULA.columnas]
  return (
    <div className="grid gap-1" style={{ gridTemplateColumns: `repeat(${columnas.length}, minmax(0, 1fr))` }}>
      {Array.from({ length: CUADRICULA.filas }, (_, f) => columnas.map((c) => {
        const v = `${f + 1}${c}`
        return (
          <button key={v} type="button" onClick={() => alElegir(v)} aria-pressed={seleccionada === v}
            className={`min-h-12 border text-[13px] font-bold ${seleccionada === v ? 'border-negro bg-amarillo' : 'border-g400 bg-blanco'}`}>
            {v}
          </button>
        )
      }))}
    </div>
  )
}
