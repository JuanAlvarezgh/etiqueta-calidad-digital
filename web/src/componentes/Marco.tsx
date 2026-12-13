import { useEffect, useState, type ReactNode } from 'react'
import { CloudOff } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { Trans, useTranslation } from 'react-i18next'
import { NavLink } from 'react-router'
import { ErrorApi } from '@/api/cliente'
import type { EstadoConexion } from '@/api/tiempoReal'
import { textoDe } from '@/i18n/textos'
import { vibrarError } from '@/nativo/sentidos'
import { useSinRed } from '@/sinred/contexto'
import { descartar, GuardadoLocal } from '@/sinred/envio'
import type { Sesion } from '@/sesion/sesion'
import { Cabecera } from './Cabecera'

// Barra siempre visible: si se cae la red, la persona lo sabe antes de tocar nada. Lo que se hizo sin red
// queda guardado en el dispositivo y se envía solo; lo que el servidor no aceptó se muestra con su motivo.
export function BarraConexion({ estado }: { estado: EstadoConexion }) {
  const { t } = useTranslation()
  const { pendientes, sincronizando } = useSinRed()
  const [abierta, setAbierta] = useState(false)
  const enCola = pendientes.filter((p) => p.estado === 'pendiente').length
  const rechazados = pendientes.filter((p) => p.estado === 'rechazado')
  const sinRed = estado !== 'en-linea' || !navigator.onLine

  return (
    <>
      {enCola > 0 && (
        <div role="status" className="flex items-center gap-2 bg-ambar px-4 py-1.5 text-sm font-bold text-blanco">
          <CloudOff size={16} aria-hidden />
          {sinRed ? t('conexion.guardados', { count: enCola }) : `${t('conexion.enviando', { count: enCola })}${sincronizando ? '…' : ''}`}
        </div>
      )}
      {enCola === 0 && sinRed && (
        <div role="status" className="bg-ambar px-4 py-1.5 text-sm font-bold text-blanco">
          {estado === 'reconectando' ? t('conexion.reconectando') : t('conexion.sinConexion')}
        </div>
      )}
      {rechazados.length > 0 && (
        <div className="bg-rojo px-4 py-1.5 text-sm text-blanco">
          <button className="font-bold underline" onClick={() => setAbierta((x) => !x)}>
            {t('conexion.rechazados', { count: rechazados.length })} · {abierta ? t('comun.ocultar') : t('comun.ver')}
          </button>
          {abierta && (
            <ul className="mt-2 flex flex-col gap-1.5">
              {rechazados.map((p) => (
                <li key={p.eventoId} className="flex items-center gap-2 bg-blanco/10 px-2 py-1.5">
                  <span className="min-w-0 flex-1"><b>{p.descripcion}</b> · {textoDe(p.mensaje) || p.motivo}</span>
                  <button className="border border-blanco px-2 py-1 text-xs font-bold" onClick={() => void descartar(p.eventoId)}>{t('conexion.descartar')}</button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </>
  )
}

export interface ItemNav { a: string; texto: string; icono: LucideIcon; fin?: boolean }

// Navegación inferior del celular: icono y texto, zonas de 60 px para usar con guantes.
export function NavInferior({ items }: { items: ItemNav[] }) {
  return (
    <nav className="sticky bottom-0 z-20 grid border-t border-g300 bg-blanco pb-[env(safe-area-inset-bottom)]" style={{ gridTemplateColumns: `repeat(${items.length}, minmax(0, 1fr))` }}>
      {items.map(({ a, texto, icono: Icono, fin }) => (
        <NavLink key={a} to={a} end={fin}
          className={({ isActive }) => `flex min-h-15 flex-col items-center justify-center gap-1 text-xs font-semibold ${isActive ? 'text-negro shadow-[inset_0_3px_0_var(--color-negro)]' : 'text-g600'}`}>
          <Icono size={22} aria-hidden />{texto}
        </NavLink>
      ))}
    </nav>
  )
}

export function Marco({ sesion, titulo, conexion, extra, nav, children, ancho = 'celular' }: {
  sesion: Sesion
  titulo: string
  conexion: EstadoConexion
  extra?: ReactNode
  nav?: ItemNav[]
  children: ReactNode
  ancho?: 'celular' | 'tableta'
}) {
  return (
    <div className={`mx-auto flex min-h-full w-full flex-col bg-blanco ${ancho === 'celular' ? 'max-w-[480px]' : 'max-w-[1100px]'}`}>
      <Cabecera sesion={sesion} titulo={titulo} extra={extra} conexion={conexion} />
      <BarraConexion estado={conexion} />
      <main className="flex flex-1 flex-col gap-3.5 p-4">{children}</main>
      {nav && <NavInferior items={nav} />}
    </div>
  )
}

// El mensaje de la regla de negocio se muestra completo: está escrito para la persona de la línea.
export function MensajeError({ error }: { error: unknown }) {
  const { t } = useTranslation()
  const { pendientes } = useSinRed()
  const esFallo = !!error && !(error instanceof GuardadoLocal)
  // Un error de verdad también se siente: doble vibración, para quien no está mirando la pantalla.
  useEffect(() => { if (esFallo) vibrarError() }, [esFallo, error])
  if (!error) return null
  if (error instanceof GuardadoLocal) {
    // Cuando la cola ya lo envió (o el servidor lo rechazó y la barra roja lo muestra), el aviso sobra.
    if (!pendientes.some((p) => p.eventoId === error.eventoId && p.estado === 'pendiente')) return null
    return <div role="status" className="caja caja-aviso text-sm"><Trans t={t} i18nKey="conexion.guardadoAviso" components={{ b: <b /> }} /></div>
  }
  const texto = error instanceof ErrorApi ? error.texto : t('comun.sinServidor')
  return <div role="alert" className="caja caja-alerta text-sm">{texto}</div>
}

export function Cargando() {
  const { t } = useTranslation()
  return <div className="apagado py-6 text-center">{t('comun.cargando')}</div>
}
