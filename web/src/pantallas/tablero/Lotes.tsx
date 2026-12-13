import { CircleAlert, CircleCheck, CircleMinus } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useLotes, type LotesDelDia } from '@/api/consultas'
import { nombreBase } from '@/componentes/formato'
import { numero, tc } from '@/i18n/textos'
import { Tarjeta } from './Graficos'

type Lote = LotesDelDia['lotes'][number]

const TONO: Record<Lote['perfil']['nivel'], string> = {
  Alto: 'border-t-rojo bg-t-tarjeta text-t-rojo',
  Normal: 'border-g400 text-t-texto',
  Bajo: 'border-t-verde bg-t-tarjeta text-t-verde',
  SinDatos: 'border-g300 text-t-texto2',
}

const PROXIMOS = 3

// Predicción por lote, sin IA: para cada lote del secuencial del día, qué tanto fallan los carros iguales
// (misma versión y destino) de los últimos 30 días y qué problemas les pasan más que al resto de la planta.
// Primero los lotes que todavía no pasan por base rodante: son los que vienen.
export function LotesDelDiaTablero({ fecha }: { fecha: string }) {
  const { t } = useTranslation()
  const lotes = useLotes(fecha)
  const [todos, setTodos] = useState(false)
  const d = lotes.data
  const ordenados = d ? [...d.lotes.filter((l) => l.asignados < l.cantidad), ...d.lotes.filter((l) => l.asignados >= l.cantidad)] : []
  const visibles = todos ? ordenados : ordenados.slice(0, PROXIMOS)
  return (
    <Tarjeta titulo={t('lotes.titulo')} sub={d ? t('lotes.sub', { dias: d.diasDeHistoria }) : undefined}>
      {!d && <p className="text-sm text-t-texto2">{t('comun.cargando')}</p>}
      {d?.lotes.length === 0 && <p className="text-sm text-t-texto2">{t('lotes.sinSecuencial')}</p>}
      {!!d?.lotes.length && (
        <div>
          <div className="flex flex-col gap-3 md:hidden">
            {visibles.map((l) => {
              const principal = l.perfil.problemas[0]
              return <article key={`${l.prefijo}${l.lote}`} className="border border-t-borde bg-t-tarjeta p-3.5">
                <div className="flex items-start justify-between gap-3"><div><b className="codigo block text-[16px]">{l.prefijo} {l.lote}</b><span className="text-sm text-t-texto2">{l.version} · {l.destino}</span></div><Riesgo lote={l} /></div>
                <dl className="mt-3 grid grid-cols-2 gap-3 border-t border-t-borde pt-3 text-sm"><div><dt className="text-t-texto2">{t('lotes.avance')}</dt><dd className="mt-0.5 font-extrabold">{t('lotes.asignados', { n: l.asignados, de: l.cantidad })}</dd></div><div><dt className="text-t-texto2">{t('supervisor.lotes.problema')}</dt><dd className="mt-0.5 font-extrabold">{principal ? tc(principal.problema) : t('lotes.pocosDatos')}</dd></div></dl>
              </article>
            })}
          </div>
          <div className="hidden overflow-x-auto md:block"><table className="w-full text-sm tabular-nums">
            <thead>
              <tr className="text-left text-xs text-t-texto2">
                <th className="py-1 pr-2 font-bold">{t('lotes.lote')}</th>
                <th className="pr-2 font-bold">{t('lotes.avance')}</th>
                <th className="pr-2 font-bold">{t('lotes.riesgo')}</th>
                <th className="font-bold">{t('lotes.suelenTener')}</th>
              </tr>
            </thead>
            <tbody>
              {visibles.map((l) => (
                <tr key={`${l.prefijo}${l.lote}`} className="border-t border-t-borde align-top hover:bg-g50">
                  <td className="py-2 pr-2">
                    <b className="block text-[15px] whitespace-nowrap">{l.prefijo} {l.lote}</b>
                    <span className="text-[13px] text-t-texto2">{l.version} · {l.destino} · {t('comun.turno', { id: l.turno })}</span>
                  </td>
                  <td className="py-2 pr-2 text-[13px] whitespace-nowrap">
                    {t('lotes.asignados', { n: l.asignados, de: l.cantidad })}<br /><span className="text-t-texto2">{t('lotes.certificados', { n: l.certificados })}</span>
                  </td>
                  <td className="py-2 pr-2">
                    <Riesgo lote={l} />
                    {l.perfil.nivel !== 'SinDatos' && (
                      <span className="mt-1 block text-[12px] text-t-texto2 whitespace-nowrap">
                        {t('lotes.conDefectos', { propio: numero(l.perfil.porcentajeConDefectos), planta: numero(l.perfil.porcentajePlanta) })}
                      </span>
                    )}
                  </td>
                  <td className="py-2 text-[13px]">
                    {l.perfil.nivel === 'SinDatos'
                      ? <span className="text-t-texto2">{t('lotes.pocosDatos')}</span>
                      : l.perfil.problemas.map((p) => (
                          <span key={`${p.base}${p.problema}${p.donde}`} className="block">
                            {p.propio && <b className="text-t-rojo" title={t('lotes.propio')}>▲ </b>}
                            {tc(p.problema)} · {tc(p.donde)} <span className="text-t-texto2">({nombreBase(p.base)})</span>{' '}
                            <b>{numero(p.porcentaje)} %</b> <span className="text-t-texto2">{t('lotes.planta', { pct: numero(p.porcentajePlanta) })}</span>
                          </span>
                        ))}
                    {l.perfil.nivel !== 'SinDatos' && <span className="mt-0.5 block text-[11px] text-t-texto2">{t(`lotes.comparado.${l.perfil.comparado}`, { n: l.perfil.carros })}</span>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table></div>
          {ordenados.length > PROXIMOS && (
            <button className="filtro mt-2" onClick={() => setTodos((x) => !x)}>
              {todos ? t('lotes.verProximos', { n: PROXIMOS }) : t('lotes.verTodos', { n: ordenados.length })}
            </button>
          )}
        </div>
      )}
    </Tarjeta>
  )
}

function Riesgo({ lote }: { lote: Lote }) {
  const { t } = useTranslation()
  const Icono = lote.perfil.nivel === 'Alto' ? CircleAlert : lote.perfil.nivel === 'Bajo' ? CircleCheck : CircleMinus
  return <span className={`inline-flex items-center gap-1 border px-2 py-0.5 text-xs font-extrabold whitespace-nowrap ${TONO[lote.perfil.nivel]}`}><Icono size={14} aria-hidden />{t(`lotes.nivel.${lote.perfil.nivel}`)}</span>
}
