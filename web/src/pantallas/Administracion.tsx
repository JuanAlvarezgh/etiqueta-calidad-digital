import { useTranslation } from 'react-i18next'
import { NavLink, Navigate, Route, Routes } from 'react-router'
import type { EstadoConexion } from '@/api/tiempoReal'
import { Marco } from '@/componentes/Marco'
import type { Sesion } from '@/sesion/sesion'
import { Catalogos } from './admin/Catalogos'
import { Personas } from './admin/Personas'
import { Sesiones } from './admin/Sesiones'
import { Tarjetas } from './admin/Tarjetas'

// Administración de la planta: quién entra, desde qué dispositivo, las listas que define calidad y las tarjetas.
export function Administracion({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const pestana = ({ isActive }: { isActive: boolean }) =>
    `min-h-12 px-4 py-3 font-bold whitespace-nowrap ${isActive ? 'text-negro shadow-[inset_0_-3px_0_var(--color-negro)]' : 'text-g600'}`
  return (
    <Marco sesion={sesion} titulo={t('roles.Administrador')} conexion={conexion} ancho="tableta">
      <nav className="-mx-4 -mt-4 flex overflow-x-auto border-b border-g300 px-4">
        <NavLink to="/admin/personas" className={pestana}>{t('admin.pestanas.personas')}</NavLink>
        <NavLink to="/admin/sesiones" className={pestana}>{t('admin.pestanas.sesiones')}</NavLink>
        <NavLink to="/admin/catalogos" className={pestana}>{t('admin.pestanas.catalogos')}</NavLink>
        <NavLink to="/admin/tarjetas" className={pestana}>{t('admin.pestanas.tarjetas')}</NavLink>
      </nav>
      <Routes>
        <Route index element={<Navigate to="personas" replace />} />
        <Route path="personas" element={<Personas />} />
        <Route path="sesiones" element={<Sesiones />} />
        <Route path="catalogos" element={<Catalogos />} />
        <Route path="tarjetas" element={<Tarjetas />} />
      </Routes>
    </Marco>
  )
}
