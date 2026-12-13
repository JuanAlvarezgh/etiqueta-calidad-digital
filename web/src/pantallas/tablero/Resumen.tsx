import { Copy, Printer } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router'
import { useResumen } from '@/api/consultas'
import { fecha as formatoFecha } from '@/i18n/textos'
import { horaPlanta } from '@/util/hora'
import { parrafos } from './resumenTexto'

export function ResumenDelTurno() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const [eleccion, setEleccion] = useState<{ fecha: string; turno: 'A' | 'B' } | null>(null)
  const resumen = useResumen(eleccion?.fecha, eleccion?.turno)
  const [copiado, setCopiado] = useState(false)
  const r = resumen.data
  const textos = r ? parrafos(r, t) : []
  const titulo = r ? t('resumen.titulo', { id: r.turno, dia: formatoFecha(`${r.dia}T12:00:00-05:00`, { weekday: 'long', day: 'numeric', month: 'long' }) }) : ''
  const horario = r ? `${horaPlanta(r.inicio)} – ${horaPlanta(r.fin)}${r.enCurso ? ` · ${t('resumen.enCurso')}` : ''}` : ''

  const copiar = async () => {
    await navigator.clipboard.writeText([titulo, horario, '', ...textos].join('\n'))
    setCopiado(true)
    window.setTimeout(() => setCopiado(false), 2000)
  }

  return (
    <div className="mx-auto flex max-w-[860px] flex-col gap-3">
      <div className="no-imprimir flex flex-wrap items-center gap-2">
        <button className="btn min-h-12 px-3 py-1.5" onClick={() => ir('/supervisor')}>‹ {t('tablero.titulo')}</button>
        <input type="date" aria-label={t('preparador.fecha')} className="min-h-10 border border-g400 bg-blanco px-2 text-t-texto"
          value={eleccion?.fecha ?? r?.dia ?? ''} onChange={(e) => e.target.value && setEleccion({ fecha: e.target.value, turno: eleccion?.turno ?? (r?.turno === 'B' ? 'B' : 'A') })} />
        {(['A', 'B'] as const).map((x) => (
          <button key={x} aria-pressed={(eleccion?.turno ?? r?.turno) === x}
            onClick={() => setEleccion({ fecha: eleccion?.fecha ?? r?.dia ?? '', turno: x })} className="filtro">
            {t('comun.turno', { id: x })}
          </button>
        ))}
        <span className="flex-1" />
        <button className="btn min-h-12 px-3 py-1.5 text-sm" disabled={!r} onClick={() => window.print()}><Printer size={16} aria-hidden /> {t('resumen.imprimir')}</button>
        <button className="btn min-h-12 px-3 py-1.5 text-sm" disabled={!r} onClick={() => void copiar()}><Copy size={16} aria-hidden /> {copiado ? t('resumen.copiado') : t('resumen.copiar')}</button>
      </div>

      <article className="resumen-imprimible flex flex-col gap-3 border border-t-borde bg-blanco p-6 text-negro">
        {!r && <p>{t('comun.cargando')}</p>}
        {r && (
          <>
            <header>
              <h1 className="titulo">{titulo}</h1>
              <p className="apagado">{horario}</p>
            </header>
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
              {[[r.planeados, 'resumen.planeados'], [r.asignados, 'resumen.asignados'], [r.certificados, 'resumen.certificados'], [r.defectos, 'resumen.defectosCifra']].map(([v, k]) => (
                <div key={k} className="border border-g300 p-3"><div className="text-3xl leading-none font-extrabold">{v}</div><div className="mt-1 text-[13px] text-g600">{t(String(k))}</div></div>
              ))}
            </div>
            {textos.map((p, i) => <p key={i} className="text-[16px] leading-relaxed">{p}</p>)}
          </>
        )}
      </article>
    </div>
  )
}
