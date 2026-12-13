import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

// Las acciones que no se deshacen con un toque (cerrar sesiones, desactivar, restablecer la clave) piden
// una segunda confirmación en el mismo lugar, con lo que va a pasar escrito.
export function Confirmar({ boton, aviso, peligro, ocupado, alConfirmar }: {
  boton: ReactNode
  aviso: ReactNode
  peligro?: boolean
  ocupado?: boolean
  alConfirmar: () => void
}) {
  const { t } = useTranslation()
  const [abierto, setAbierto] = useState(false)
  if (!abierto) {
    return <button className={`btn w-full ${peligro ? 'btn-peligro' : ''}`} disabled={ocupado} onClick={() => setAbierto(true)}>{boton}</button>
  }
  return (
    <div className="caja caja-aviso text-sm" role="alertdialog">
      {aviso}
      <div className="mt-2.5 flex gap-2">
        <button className="btn btn-peligro flex-1" onClick={() => { setAbierto(false); alConfirmar() }}>{t('admin.confirmar')}</button>
        <button className="btn flex-1" onClick={() => setAbierto(false)}>{t('comun.cancelar')}</button>
      </div>
    </div>
  )
}
