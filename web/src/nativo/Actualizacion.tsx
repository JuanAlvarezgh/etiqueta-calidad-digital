import { Download, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { esNativa, sistema, url } from './plataforma'
import { VERSION_APP } from './version'

// En Android la interfaz viaja dentro del APK: si se publica uno nuevo, la app instalada no se entera sola.
// Al abrir y al volver a la app se compara la versión propia con la publicada; si hay una más nueva, una
// franja arriba ofrece bajarla (abre la página de descarga en el navegador). En el iPhone y en la web la
// interfaz se actualiza sola, así que no hace falta.
export function AvisoActualizacion() {
  const { t } = useTranslation()
  const [nueva, setNueva] = useState<string | null>(null)
  const [oculto, setOculto] = useState(false)

  useEffect(() => {
    if (!esNativa || sistema !== 'android' || VERSION_APP === 'desarrollo') return
    const revisar = () => {
      if (document.visibilityState !== 'visible') return
      fetch(url('/api/version'), { cache: 'no-store' })
        .then((r) => (r.ok ? (r.json() as Promise<{ version?: string }>) : null))
        .then((v) => { if (v?.version && v.version > VERSION_APP) setNueva(v.version) })
        .catch(() => undefined)
    }
    revisar()
    document.addEventListener('visibilitychange', revisar)
    return () => document.removeEventListener('visibilitychange', revisar)
  }, [])

  if (!nueva || oculto) return null
  return (
    <div role="status" className="fixed inset-x-0 top-0 z-40 flex items-center gap-3 bg-negro px-4 pt-[max(0.75rem,env(safe-area-inset-top))] pb-3 text-blanco">
      <Download className="shrink-0" aria-hidden />
      <span className="flex-1 text-[15px] leading-snug">{t('actualizacion.hay')}</span>
      <a className="btn btn-acento min-h-11 px-3 py-1.5" href={url('/descargar')}>{t('actualizacion.boton')}</a>
      <button className="grid h-11 w-11 shrink-0 place-items-center" aria-label={t('actualizacion.despues')} onClick={() => setOculto(true)}>
        <X aria-hidden />
      </button>
    </div>
  )
}
