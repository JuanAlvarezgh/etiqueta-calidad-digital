import { useTranslation } from 'react-i18next'
import { useCerrarSesion, useSesionesAdmin } from '@/api/admin'
import { Chip } from '@/componentes/Carro'
import { Confirmar } from '@/componentes/Confirmar'
import { nombreBase } from '@/componentes/formato'
import { Cargando, MensajeError } from '@/componentes/Marco'
import { fecha } from '@/i18n/textos'
import { horaPlanta } from '@/util/hora'

const cuando = (v: string) => fecha(v, { weekday: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit', hourCycle: 'h23' })

// Quién está dentro ahora y desde qué dispositivo. Un celular perdido se cierra aquí sin esperar al cambio de turno.
export function Sesiones() {
  const { t } = useTranslation()
  const sesiones = useSesionesAdmin()
  const cerrar = useCerrarSesion()

  return (
    <div className="flex flex-col gap-3">
      <h1 className="titulo">{t('admin.sesiones.titulo')}</h1>
      <p className="apagado -mt-2">{t('admin.sesiones.explicacion')}</p>
      {sesiones.isPending && <Cargando />}
      <MensajeError error={sesiones.error ?? cerrar.error} />
      {sesiones.data?.length === 0 && <div className="caja caja-gris">{t('admin.sesiones.ninguna')}</div>}
      <div className="flex flex-col border-t border-g300">
        {sesiones.data?.map((s) => (
          <div key={s.id} className="grid items-center gap-3 border-b border-g300 px-1 py-3 md:grid-cols-[1.3fr_1fr_1fr_190px]">
            <div className="min-w-0">
              <b className="block truncate text-[15px]">{s.nombre} <span className="font-normal text-g600">· {s.usuario}</span></b>
              <span className="text-[13px] text-g600">{[t(`roles.${s.rol}`), s.base && nombreBase(s.base)].filter(Boolean).join(' · ')}</span>
            </div>
            <div className="min-w-0 text-[13px]">
              {s.aparato && <b className="block truncate">{s.aparato}</b>}
              <span className="block truncate font-mono text-g600" title={s.dispositivo}>{s.dispositivo}</span>
              {s.ip && <span className="text-g600">{t('admin.sesiones.ip', { ip: s.ip })}</span>}
            </div>
            <div className="text-[13px]">
              {t('admin.sesiones.desde', { cuando: cuando(s.inicio) })}<br />
              <span className="text-g600">{t('admin.sesiones.vence', { hora: horaPlanta(s.vence) })}</span>
            </div>
            <div>
              {s.esLaMia
                ? <Chip tono="neutro">{t('admin.sesiones.estaSesion')}</Chip>
                : <Confirmar boton={t('admin.sesiones.cerrar')} ocupado={cerrar.isPending}
                    aviso={t('admin.sesiones.avisoCerrar', { nombre: s.nombre })} alConfirmar={() => cerrar.mutate(s.id)} />}
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}
