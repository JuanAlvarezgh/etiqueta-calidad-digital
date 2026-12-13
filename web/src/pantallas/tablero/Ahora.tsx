import { BellRing, Repeat } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useAtenderLlamado, useConteos, useLlamados, useTrazabilidad, type VistaTurno } from '@/api/consultas'
import { nombreBase, nombreUbicacion } from '@/componentes/formato'
import { MensajeError } from '@/componentes/Marco'
import { tc } from '@/i18n/textos'
import { useAhora } from '@/util/hora'
import { BarrasH, ColumnasPorHora, Tarjeta } from './Graficos'
import { formato } from './numeros'

// La primera vista responde a una sola pregunta: si la supervision debe actuar ya.
export function Ahora({ turno }: { turno: VistaTurno }) {
  const { t } = useTranslation()
  const conteos = useConteos(turno)
  const llamados = useLlamados()
  const trazabilidad = useTrazabilidad(turno)
  const atender = useAtenderLlamado()
  const ahora = useAhora()
  if (!conteos.data) return <div className="text-t-texto2">{t('comun.cargando')}</div>

  const d = conteos.data
  const enLinea = d.enLinea.reduce((total, ubicacion) => total + ubicacion.carros, 0)
  const mayor = [...d.porBase].sort((a, b) => b.defectos - a.defectos)[0]
  const urgencias = (llamados.data?.length ?? 0) + (trazabilidad.data?.repeticiones.length ?? 0)
  const tope = Math.max(d.notificados, d.notificadosNormal, 1) * 1.2
  const progreso = Math.min(100, (100 * d.notificados) / tope)
  const normal = Math.min(100, (100 * d.notificadosNormal) / tope)

  return (
    <div className={`flex flex-col gap-4 transition-opacity ${conteos.isPlaceholderData || conteos.isFetching ? 'opacity-80' : ''}`}>
      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_360px]">
        <div className="flex min-w-0 flex-col gap-4">
          <section className="border border-amarillo bg-amarillo p-4 text-negro">
            <p className="text-sm font-extrabold">{t('supervisor.ahora.principal')}</p>
            <div className="mt-1 flex items-end gap-3"><strong className="text-[56px] leading-none tabular-nums">{formato(d.notificados)}</strong><span className="pb-1 text-sm">{t('supervisor.ahora.carrosNotificados')}</span></div>
            <p className="mt-2 text-sm">{t('supervisor.ahora.normalAhora', { n: formato(d.notificadosNormal) })}</p>
            <div className="relative mt-2 h-4 bg-negro/20" aria-label={t('supervisor.ahora.normalAhora', { n: formato(d.notificadosNormal) })}>
              <span className="block h-full bg-negro" style={{ width: `${progreso}%` }} />
              <span className="absolute -top-1 -bottom-1 w-1 bg-blanco ring-1 ring-negro" style={{ left: `calc(${normal}% - 2px)` }} />
            </div>
          </section>

          <div className="grid grid-cols-2 gap-3">
            <Dato valor={formato(d.defectos)} etiqueta={t('supervisor.ahora.defectos')} contexto={t('supervisor.ahora.normalAhora', { n: formato(d.defectosNormal) })} />
            <Dato valor={formato(enLinea)} etiqueta={t('supervisor.ahora.enLinea')} />
          </div>

          <Tarjeta titulo={t('supervisor.ahora.porHora')} sub={d.cabecera.turno.anterior ? t('tablero.turnoCompleto') : t('tablero.horasQueFaltan')}>
            <ColumnasPorHora horas={d.porHora} />
          </Tarjeta>
          <div className="grid items-start gap-4 md:grid-cols-2">
            <Tarjeta titulo={mayor?.defectos ? t('tablero.baseConMas', { base: nombreBase(mayor.base) }) : t('tablero.defectosPorBase')}>
              <BarrasH conNormal filas={d.porBase.map((b) => ({ clave: b.base, etiqueta: nombreBase(b.base), valor: b.defectos, normal: b.normal, destacada: b.base === mayor?.base && b.defectos > 0 }))} />
            </Tarjeta>
            <Tarjeta titulo={t('tablero.dondeEstan')} sub={t('tablero.dondeEstanSub')}>
              <BarrasH filas={d.enLinea.map((u) => ({ clave: u.ubicacion, etiqueta: nombreUbicacion(u.ubicacion), valor: u.carros }))} />
            </Tarjeta>
          </div>
        </div>

        {/* Si otra persona atendió primero, se dice quién (aunque el llamado ya haya salido de la lista). */}
        {!!atender.error && <div className="max-lg:order-first lg:col-span-full"><MensajeError error={atender.error} /></div>}
        {urgencias > 0 && <aside className="flex flex-col gap-4 max-lg:order-first lg:sticky lg:top-[72px]">
          {(llamados.data?.length ?? 0) > 0 && <Tarjeta tono="alerta" titulo={<span className="flex items-center gap-2"><BellRing size={18} aria-hidden />{t('supervisor.ahora.llamados')}</span>}>
            {llamados.data?.map((l) => {
              const minutos = Math.max(0, Math.floor((ahora.getTime() - new Date(l.hora).getTime()) / 60_000))
              return <div key={l.id} className="border-t border-t-borde py-3 first:border-t-0">
                <b className="block text-[15px]">{nombreBase(l.base)}{l.puesto ? ` · ${tc(l.puesto)}` : ''}</b>
                <p className="mt-1 text-sm text-t-texto2">{l.cabina && <span className="codigo">{l.cabina} · </span>}{tc(l.texto)} · {t('supervisor.ahora.esperando', { n: minutos })}</p>
                <button className="btn btn-prim mt-3 min-h-12 w-full px-3 py-2 text-sm" disabled={atender.isPending} aria-busy={atender.isPending} onClick={() => atender.mutate(l.id)}>{t('comun.atender')}</button>
              </div>
            })}
          </Tarjeta>}
          {(trazabilidad.data?.repeticiones.length ?? 0) > 0 && <Tarjeta tono="aviso" titulo={<span className="flex items-center gap-2"><Repeat size={18} aria-hidden />{t('supervisor.ahora.repeticiones')}</span>}>
            {trazabilidad.data?.repeticiones.map((r) => <p key={`${r.problema}-${r.donde}-${r.hora}`} className="border-t border-t-borde py-2 text-sm first:border-t-0">{tc(r.problema)} · {tc(r.donde)} · {nombreBase(r.base)}</p>)}
          </Tarjeta>}
        </aside>}
      </div>
    </div>
  )
}

function Dato({ valor, etiqueta, contexto }: { valor: string; etiqueta: string; contexto?: string }) {
  return <section className="border border-t-borde bg-t-tarjeta p-4"><strong className="block text-[40px] leading-none tabular-nums">{valor}</strong><p className="mt-2 text-sm text-t-texto2">{etiqueta}</p>{contexto && <p className="mt-1 text-sm">{contexto}</p>}</section>
}
