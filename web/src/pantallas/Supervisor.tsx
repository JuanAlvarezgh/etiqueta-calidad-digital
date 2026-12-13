import { useState, type ReactNode } from 'react'
import { ChartColumn, CirclePlay, FileText, ListOrdered, Menu, TriangleAlert, TrendingUp, X } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Link, NavLink, Navigate, Route, Routes, useMatch, useNavigate } from 'react-router'
import { useConteos, useLlamados, useTrazabilidad, type VistaTurno } from '@/api/consultas'
import { EstadoEnVivo } from '@/componentes/Cabecera'
import { SelectorTema } from '@/componentes/SelectorTema'
import type { EstadoConexion } from '@/api/tiempoReal'
import { Marca } from '@/componentes/Marca'
import { useCerrarSesion, type Sesion } from '@/sesion/sesion'
import { leerLocal, guardarLocal } from '@/util/dispositivo'
import { horaPlanta, useAhora } from '@/util/hora'
import { CargarSecuencial } from './CargarSecuencial'
import { Detalle } from './Garantia'
import { Ahora } from './tablero/Ahora'
import { Prediccion } from './tablero/Prediccion'
import { ResumenDelTurno } from './tablero/Resumen'
import { Trazabilidad } from './tablero/Trazabilidad'

// Páginas que se abren desde el tablero (la hoja de un carro, el secuencial): con su botón para volver.
function Subpagina({ children }: { children: ReactNode }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  return (
    <div className="mx-auto flex max-w-[1100px] flex-col gap-3.5">
      <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/supervisor')}>‹ {t('tablero.titulo')}</button>
      {children}
    </div>
  )
}

const VISTAS: { a: string; icono: LucideIcon; aviso: 'llamados' | 'alertas' | null }[] = [
  { a: 'ahora', icono: ChartColumn, aviso: 'llamados' },
  { a: 'problemas', icono: TriangleAlert, aviso: 'alertas' },
  { a: 'pronostico', icono: TrendingUp, aviso: null },
]

const ENLACES: { a: string; texto: string; icono: LucideIcon }[] = [
  { a: '/supervisor/resumen', texto: 'resumen.abrir', icono: FileText },
  { a: '/supervisor/secuencial', texto: 'preparador.secuencial', icono: ListOrdered },
  { a: '/demo', texto: 'demo.abrir', icono: CirclePlay },
]


// Tablero del supervisor en tres partes, para la pantalla grande de la planta y el celular: en claro, en vivo.
export function Supervisor({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const [turno, setTurno] = useState<VistaTurno>(() => (leerLocal('tableroTurno') === 'anterior' ? 'anterior' : 'actual'))
  const [comparar, setComparar] = useState('ayer')
  const [menu, setMenu] = useState(false)
  const conteos = useConteos(turno)
  const llamados = useLlamados()
  const trazabilidad = useTrazabilidad(turno)
  const cerrar = useCerrarSesion()
  const ahora = useAhora()
  const vista = useMatch('/supervisor/:vista')?.params.vista
  const enTablero = VISTAS.some((v) => v.a === vista)
  const cab = conteos.data?.cabecera
  const tu = cab?.turno
  const alertas = (trazabilidad.data?.repeticiones.length ?? 0) + (trazabilidad.data?.pareto.filter((p) => p.masDeLoNormal).length ?? 0)
  const avisos = { llamados: llamados.data?.length ?? 0, alertas }

  const elegirTurno = (v: VistaTurno) => { setTurno(v); guardarLocal('tableroTurno', v) }
  // En el celular las tres partes caben lado a lado: icono arriba y el nombre debajo.
  const pestana = ({ isActive }: { isActive: boolean }) =>
    `flex min-h-12 items-center justify-center gap-2 px-3.5 py-3 font-bold whitespace-nowrap ${isActive ? 'text-t-texto shadow-[inset_0_-3px_0_var(--color-t-texto)]' : 'text-t-texto2 hover:text-t-texto'}`

  return (
    <div className="min-h-full bg-t-fondo text-t-texto">
      <header className="no-imprimir sticky top-0 z-30 border-b border-t-borde bg-blanco">
        <div className="mx-auto flex max-w-[1600px] items-center gap-3 px-4 py-2.5">
          <Marca className="h-8 w-auto aspect-[2/3] shrink-0" />
          <div className="min-w-0 leading-tight">
            <div className="flex flex-wrap items-center gap-x-2.5 gap-y-0.5">
              <span className="text-[17px] font-extrabold">{t('tablero.titulo')}</span>
            </div>
            <div className="flex flex-wrap items-center gap-x-2.5 text-[13px] text-t-texto2">
              <span>{tu ? `${t('comun.turno', { id: tu.id })} · ${horaPlanta(tu.inicio)} – ${horaPlanta(tu.fin)} · ${tu.anterior ? t('tablero.turnoCerrado') : horaPlanta(ahora)}` : t('comun.cargando')}</span>
              <EstadoEnVivo conexion={conexion} />
            </div>
          </div>

          <nav className="ml-auto hidden items-center gap-1.5 lg:flex" aria-label={t('tablero.titulo')}>
            <span className="mx-1.5 h-8 w-px bg-t-borde" aria-hidden />
            <span className="text-[13px] whitespace-nowrap text-t-texto2">{sesion.nombre}</span>
            <SelectorTema />
            <button className="btn min-h-12 px-3 py-1.5 text-sm" aria-expanded={menu} aria-controls="menu-supervisor" onClick={() => setMenu((x) => !x)}><Menu size={18} aria-hidden />{t('tablero.menu')}</button>
            <button className="btn min-h-12 px-3 py-1.5 text-sm" onClick={() => cerrar.mutate()}>{t('comun.salir')}</button>
          </nav>
          <button className="btn ml-auto min-h-10 shrink-0 px-3 py-1.5 text-sm lg:hidden" aria-expanded={menu} aria-controls="menu-supervisor" onClick={() => setMenu((x) => !x)}>
            {menu ? <X size={18} aria-hidden /> : <Menu size={18} aria-hidden />}{t('tablero.menu')}
          </button>
        </div>
        {menu && (
          <div id="menu-supervisor" className="flex flex-col border-t border-t-borde px-4 pb-3">
            {ENLACES.map(({ a, texto, icono: Icono }) => (
              <Link key={a} to={a} onClick={() => setMenu(false)} className="flex min-h-13 items-center gap-2.5 border-b border-t-borde font-bold">
                <Icono size={20} aria-hidden />{t(texto)}
              </Link>
            ))}
            <div className="flex items-center gap-3 pt-3">
              <span className="min-w-0 flex-1 truncate text-sm text-t-texto2">{sesion.nombre}</span>
              <SelectorTema />
              <button className="btn min-h-12 px-3 py-1.5 text-sm" onClick={() => cerrar.mutate()}>{t('comun.salir')}</button>
            </div>
            <div className="mt-3 flex items-center gap-1.5 border-t border-t-borde pt-3" role="group" aria-label={t('tablero.turno')}>
              <span className="mr-1 text-[13px] text-t-texto2">{t('tablero.turno')}</span>
              {(['actual', 'anterior'] as const).map((v) => <button key={v} className="filtro" onClick={() => elegirTurno(v)} aria-pressed={turno === v}>{v === 'actual' ? t('tablero.elDeAhora') : t('tablero.elAnterior')}</button>)}
            </div>
          </div>
        )}
      </header>

      {/* Un solo control, arriba, para las tres partes: qué parte y qué turno. */}
      {enTablero && (
        <div className="no-imprimir border-b border-t-borde bg-blanco">
          <div className="mx-auto flex max-w-[1600px] flex-wrap items-center gap-x-4 px-4 py-2">
            <nav className="-mx-1 hidden min-w-0 md:flex" aria-label={t('supervisor.vistas')}>
              {VISTAS.map(({ a, icono: Icono }) => (
                <NavLink key={a} to={`/supervisor/${a}`} className={pestana}>
                  <Icono size={18} aria-hidden /><span>{t(`supervisor.nav.${a}`)}</span>
                </NavLink>
              ))}
            </nav>
          </div>
        </div>
      )}

      <main className="mx-auto max-w-[1600px] p-4 pb-24 md:pb-4">
        {enTablero && cab && <p className="no-imprimir mb-3 text-[13px] text-t-texto2">{t('tablero.loNormalEs', { n: tu?.turnosDeReferencia, id: tu?.id })}</p>}
        <Routes>
          <Route index element={<Navigate to="ahora" replace />} />
          <Route path="ahora" element={<Ahora turno={turno} />} />
          <Route path="problemas" element={<Trazabilidad turno={turno} />} />
          <Route path="pronostico" element={<Prediccion turno={turno} comparar={comparar} alComparar={setComparar} />} />
          <Route path="conteos" element={<Navigate to="/supervisor/ahora" replace />} />
          <Route path="trazabilidad" element={<Navigate to="/supervisor/problemas" replace />} />
          <Route path="prediccion" element={<Navigate to="/supervisor/pronostico" replace />} />
          <Route path="carro/:cabina" element={<Subpagina><Detalle buscador={false} /></Subpagina>} />
          <Route path="resumen" element={<ResumenDelTurno />} />
          <Route path="secuencial" element={<Subpagina><CargarSecuencial /></Subpagina>} />
        </Routes>
      </main>
      {enTablero && (
        <nav className="no-imprimir fixed inset-x-0 bottom-0 z-30 grid grid-cols-3 border-t border-t-borde bg-blanco md:hidden" aria-label={t('supervisor.vistas')}>
          {VISTAS.map(({ a, icono: Icono, aviso }) => {
            const n = aviso ? avisos[aviso] : 0
            return <NavLink key={a} to={`/supervisor/${a}`} className={({ isActive }) => `relative flex min-h-16 flex-col items-center justify-center gap-1 px-1 text-center text-[13px] font-extrabold leading-tight ${isActive ? 'bg-amarillo text-negro' : 'text-t-texto2'}`}>
              <Icono size={19} aria-hidden /><span>{t(`supervisor.nav.${a}`)}</span>
              {n > 0 && <span className="absolute top-1.5 right-[calc(50%-30px)] grid h-5 min-w-5 place-items-center rounded-full bg-t-rojo px-1 text-[11px] text-blanco codigo" aria-label={t('supervisor.pendientes', { count: n })}>{n}</span>}
            </NavLink>
          })}
        </nav>
      )}
    </div>
  )
}
