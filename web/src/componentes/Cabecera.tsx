import { useSyncExternalStore, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import type { EstadoConexion } from '@/api/tiempoReal'
import { Marca } from '@/componentes/Marca'
import { tc } from '@/i18n/textos'
import { useCerrarSesion, type Sesion } from '@/sesion/sesion'
import { horaPlanta } from '@/util/hora'
import { SelectorTema } from './SelectorTema'

// En vivo o no, en todas las pantallas: un punto y la palabra, nunca solo el color.
export function EstadoEnVivo({ conexion }: { conexion: EstadoConexion }) {
  const { t } = useTranslation()
  // El aviso del servidor tarda unos segundos en notar que se cayó la red; el teléfono lo sabe al instante.
  const conRed = useSyncExternalStore((o) => {
    window.addEventListener('online', o); window.addEventListener('offline', o)
    return () => { window.removeEventListener('online', o); window.removeEventListener('offline', o) }
  }, () => navigator.onLine, () => true)
  const enLinea = conexion === 'en-linea' && conRed
  return (
    <span role="status" className={`inline-flex items-center gap-1.5 text-xs font-extrabold whitespace-nowrap ${enLinea ? 'text-verde' : 'text-ambar'}`}>
      <span className={`h-2 w-2 shrink-0 rounded-full ${enLinea ? 'bg-verde' : 'bg-ambar'}`} aria-hidden />
      {enLinea ? t('tablero.enVivo') : conRed && conexion === 'reconectando' ? t('conexion.reconectando') : t('comun.sinConexion')}
    </span>
  )
}

// Cabecera común: logo, qué pantalla es, quién firma, si está en vivo y hasta cuándo dura la sesión.
export function Cabecera({ sesion, titulo, extra, conexion }: { sesion: Sesion; titulo: string; extra?: ReactNode; conexion?: EstadoConexion }) {
  const { t } = useTranslation()
  const cerrar = useCerrarSesion()
  const turno = sesion.turno.id ? t('comun.turno', { id: sesion.turno.id }) : t('comun.fueraDeTurno')
  const lugar = [sesion.base && t(`bases.${sesion.base}`), tc(sesion.puesto)].filter(Boolean).join(' · ')

  return (
    <header className="sticky top-0 z-30 flex items-center gap-2.5 border-b border-g300 bg-blanco px-4 pt-[max(0.75rem,env(safe-area-inset-top))] pb-3">
      <Marca className="h-7 w-auto aspect-[2/3] shrink-0" />
      <div className="min-w-0 flex-1 leading-tight">
        <div className="truncate text-[15px] font-extrabold">{titulo}</div>
        <div className="flex min-w-0 items-center gap-2 text-xs font-medium text-g600">
          {conexion && <EstadoEnVivo conexion={conexion} />}
          <span className="truncate">{[sesion.nombre, lugar, turno, t('comun.hastaLas', { hora: horaPlanta(sesion.vence) })].filter(Boolean).join(' · ')}</span>
        </div>
      </div>
      <div className="flex shrink-0 items-center gap-1.5">
        {extra}
        <SelectorTema />
        <button className="btn min-h-12 px-3 py-1.5 text-sm" onClick={() => cerrar.mutate()}>{t('comun.salir')}</button>
      </div>
    </header>
  )
}
