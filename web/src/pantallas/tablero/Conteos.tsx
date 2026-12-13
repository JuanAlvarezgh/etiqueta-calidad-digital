import { useTranslation } from 'react-i18next'
import { useAtenderLlamado, useConteos, useLlamados, type VistaTurno } from '@/api/consultas'
import { nombreBase, nombreUbicacion } from '@/componentes/formato'
import { tc } from '@/i18n/textos'
import { horaPlanta } from '@/util/hora'
import { BarrasH, Cifra, ColumnasPorHora, Cuenta, Tarjeta } from './Graficos'
import { formato } from './numeros'

// 1 · Conteos: solo cifras y gráficas, sin fórmulas ni porcentajes.
export function Conteos({ turno }: { turno: VistaTurno }) {
  const { t } = useTranslation()
  const c = useConteos(turno)
  const llamados = useLlamados()
  const atender = useAtenderLlamado()
  if (!c.data) return <div className="text-t-texto2">{t('comun.cargando')}</div>

  const d = c.data
  const enLinea = d.enLinea.reduce((a, u) => a + u.carros, 0)
  const mayor = [...d.porBase].sort((a, b) => b.defectos - a.defectos)[0]
  const anterior = d.cabecera.turno.anterior
  const notificados = anterior ? t('tablero.notificadosTurno') : t('tablero.notificadosHasta', { hora: horaPlanta(d.cabecera.turno.hasta) })

  return (
    <div className={`flex flex-col gap-4 transition-opacity ${c.isPlaceholderData || c.isFetching ? 'opacity-80' : ''}`}>
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">
        <Cifra principal valor={d.notificados} etiqueta={notificados} contexto={t('tablero.loNormalValor', { valor: formato(d.notificadosNormal) })} />
        <Cifra valor={d.sinDefectos} etiqueta={t('tablero.sinDefectos')} />
        <Cifra valor={d.defectos} etiqueta={t('tablero.defectosEncontrados')} contexto={t('tablero.loNormalValor', { valor: formato(d.defectosNormal) })} />
        <Cifra valor={enLinea} etiqueta={t('tablero.enLineaAhora')} />
        <Cifra valor={d.llamadosAbiertos} etiqueta={t('tablero.llamadosAbiertos')} />
      </div>

      {/* Las gráficas a la izquierda; los llamados, que piden acción, a la derecha (en el celular, primero). */}
      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(320px,400px)]">
        <div className="flex min-w-0 flex-col gap-4">
          <Tarjeta titulo={t('tablero.porHora')} sub={anterior ? t('tablero.turnoCompleto') : t('tablero.horasQueFaltan')}>
            <ColumnasPorHora horas={d.porHora} />
          </Tarjeta>
          <div className="grid items-start gap-4 md:grid-cols-2">
            <Tarjeta titulo={mayor && mayor.defectos > 0 ? t('tablero.baseConMas', { base: nombreBase(mayor.base) }) : t('tablero.defectosPorBase')} sub={t('tablero.defectosCadaBase')}>
              <BarrasH conNormal filas={d.porBase.map((b) => ({ clave: b.base!, etiqueta: nombreBase(b.base), valor: b.defectos, normal: b.normal, destacada: b.base === mayor?.base && b.defectos > 0 }))} />
            </Tarjeta>
            <Tarjeta titulo={t('tablero.dondeEstan')} sub={t('tablero.dondeEstanSub')}>
              <BarrasH filas={d.enLinea.map((u) => ({ clave: u.ubicacion, etiqueta: nombreUbicacion(u.ubicacion), valor: u.carros }))} />
            </Tarjeta>
          </div>
        </div>

        <Tarjeta className="max-lg:order-first lg:sticky lg:top-[72px]" titulo={t('tablero.llamadosAbiertos')} sub={t('tablero.quienAtiende')}
          extra={<Cuenta n={llamados.data?.length ?? 0} alerta />}>
          {llamados.data?.length ? (
            <div className="flex flex-col lg:max-h-[calc(100vh-260px)] lg:overflow-y-auto">
              {llamados.data.map((l) => (
                <div key={l.id} className="flex items-center gap-3 border-t border-t-borde py-2.5">
                  <div className="min-w-0 flex-1 leading-snug">
                    <b className="block text-[15px]">{nombreBase(l.base)}{l.puesto ? ` · ${tc(l.puesto)}` : ''}{l.cabina ? ` · ${t('carro.cabina', { cabina: l.cabina })}` : ''}</b>
                    <span className="text-[13px] text-t-texto2">{tc(l.texto)} · {horaPlanta(l.hora)}</span>
                  </div>
                  <button className="btn min-h-12 shrink-0 px-3 py-1.5 text-sm" disabled={atender.isPending} aria-busy={atender.isPending} onClick={() => atender.mutate(l.id)}>{t('comun.atender')}</button>
                </div>
              ))}
            </div>
          ) : <p className="text-sm text-t-texto2">{t('tablero.sinLlamados')}</p>}
        </Tarjeta>
      </div>
    </div>
  )
}
