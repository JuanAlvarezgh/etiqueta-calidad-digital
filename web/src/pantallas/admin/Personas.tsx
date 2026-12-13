import { Copy, KeyRound, UserPlus } from 'lucide-react'
import { useState, type FormEvent, type ReactNode } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import {
  useActivarUsuario, useCerrarSesionesDe, useCrearUsuario, useDesactivarUsuario, useEditarUsuario, useRestablecerClave,
  useUsuariosAdmin, type BaseLinea, type ClaveTemporal, type Rol, type UsuarioAdmin,
} from '@/api/admin'
import { Chip } from '@/componentes/Carro'
import { Confirmar } from '@/componentes/Confirmar'
import { nombreBase } from '@/componentes/formato'
import { Cargando, MensajeError } from '@/componentes/Marco'
import { IDIOMAS } from '@/i18n'
import { fecha, tc } from '@/i18n/textos'

const ROLES: Rol[] = ['Preparador', 'Operario', 'Inspector', 'Recuperador', 'ControlFinal', 'PagadorFinal', 'Supervisor', 'Garantia', 'Administrador']

// Las mismas reglas que valida el servidor: aquí solo sirven para ofrecer las opciones correctas.
const BASES_DE_ROL: Record<Rol, BaseLinea[]> = {
  Preparador: ['Soldadura'],
  Operario: ['Soldadura', 'Pintura', 'Ensamble'],
  Inspector: ['Soldadura', 'Pintura', 'Ensamble', 'Madc'],
  Recuperador: ['Soldadura', 'Pintura', 'Ensamble', 'Madc'],
  ControlFinal: ['ControlesFinales'],
  PagadorFinal: ['Madc'],
  Supervisor: [], Garantia: [], Administrador: [],
}

const cuando = (v: string) => fecha(v, { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hourCycle: 'h23' })

export function Personas() {
  const { t } = useTranslation()
  const usuarios = useUsuariosAdmin()
  const [buscar, setBuscar] = useState('')
  const [rol, setRol] = useState<Rol | ''>('')
  const [inactivas, setInactivas] = useState(false)
  const [elegida, setElegida] = useState<string | null>(null)
  const [clave, setClave] = useState<ClaveTemporal | null>(null)

  const q = buscar.trim().toLowerCase()
  const lista = (usuarios.data ?? []).filter((u) =>
    (inactivas || u.activo) && (!rol || u.rol === rol) &&
    (!q || u.nombre.toLowerCase().includes(q) || u.usuario.includes(q) || (u.sello ?? '').toLowerCase().includes(q)))
  const persona = usuarios.data?.find((u) => u.usuario === elegida)

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.1fr_1fr] [&>*]:min-w-0">
      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h1 className="titulo">{t('admin.personas.titulo')}</h1>
          <button className="btn btn-prim" onClick={() => { setElegida('nueva'); setClave(null) }}><UserPlus aria-hidden /> {t('admin.personas.nueva')}</button>
        </div>
        <div className="flex flex-wrap gap-2">
          <label htmlFor="buscar-persona" className="sr-only">{t('admin.personas.buscar')}</label>
          <input id="buscar-persona" className="campo min-w-0 flex-1" value={buscar} onChange={(e) => setBuscar(e.target.value)} placeholder={t('admin.personas.buscar')} />
          <label htmlFor="filtro-rol" className="sr-only">{t('admin.personas.rol')}</label>
          <select id="filtro-rol" className="campo w-auto" value={rol} onChange={(e) => setRol(e.target.value as Rol | '')}>
            <option value="">{t('admin.personas.todosLosRoles')}</option>
            {ROLES.map((r) => <option key={r} value={r}>{t(`roles.${r}`)}</option>)}
          </select>
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={inactivas} onChange={(e) => setInactivas(e.target.checked)} /> {t('admin.personas.verInactivas')}
        </label>
        {usuarios.isPending && <Cargando />}
        <MensajeError error={usuarios.error} />
        <div className="flex flex-col border-t border-g300">
          {usuarios.data && lista.length === 0 && <div className="apagado py-3">{t('admin.personas.nadie')}</div>}
          {lista.map((u) => (
            <button key={u.usuario} onClick={() => { setElegida(u.usuario); setClave(null) }} aria-pressed={elegida === u.usuario}
              className={`flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-2.5 text-left hover:bg-g100 ${elegida === u.usuario ? 'bg-g100' : ''}`}>
              <div className="min-w-0 flex-1">
                <b className="block truncate text-[15px]">{u.nombre} <span className="font-normal text-g600">· {u.usuario}</span></b>
                <span className="block truncate text-[13px] text-g600">{descripcion(u, t)}</span>
              </div>
              <span className="flex shrink-0 flex-wrap justify-end gap-1">
                {!u.activo && <Chip tono="neutro">{t('admin.personas.inactiva')}</Chip>}
                {u.activo && u.debeCambiarClave && <Chip tono="ambar">{t('admin.personas.claveTemporal')}</Chip>}
                {u.sesionesAbiertas > 0 && <Chip tono="verde">{t('admin.personas.sesiones', { count: u.sesionesAbiertas })}</Chip>}
              </span>
            </button>
          ))}
        </div>
      </div>

      <div className="flex flex-col gap-3">
        {clave && <ClaveEntregada clave={clave} alCerrar={() => setClave(null)} />}
        {elegida === 'nueva'
          ? <Nueva alCrear={(c) => { setClave(c); setElegida(c.usuario.usuario) }} alCancelar={() => setElegida(null)} />
          : persona
            ? <Ficha key={persona.usuario} persona={persona} alClave={setClave} />
            : <div className="caja caja-gris">{t('admin.personas.elija')}</div>}
      </div>
    </div>
  )
}

function descripcion(u: UsuarioAdmin, t: (k: string, o?: Record<string, unknown>) => string) {
  return [t(`roles.${u.rol}`), u.base && nombreBase(u.base), u.sello && t('admin.personas.sello', { sello: u.sello }), u.rol !== 'Recuperador' && u.puesto && tc(u.puesto)]
    .filter(Boolean).join(' · ')
}

// La contraseña temporal se ve una sola vez: se entrega en persona y al entrar se cambia.
function ClaveEntregada({ clave, alCerrar }: { clave: ClaveTemporal; alCerrar: () => void }) {
  const { t } = useTranslation()
  const [copiada, setCopiada] = useState(false)
  return (
    <div className="caja caja-ok" role="status">
      <b>{t('admin.clave.titulo', { nombre: clave.usuario.nombre })}</b>
      <div className="my-2 font-mono text-[28px] font-extrabold tracking-wider break-all" data-clave>{clave.claveTemporal}</div>
      <p className="text-sm">{t('admin.clave.explicacion')}</p>
      <div className="mt-2.5 flex gap-2">
        <button className="btn flex-1" onClick={() => { void navigator.clipboard?.writeText(clave.claveTemporal).then(() => setCopiada(true)) }}>
          <Copy aria-hidden /> {copiada ? t('admin.clave.copiada') : t('admin.clave.copiar')}
        </button>
        <button className="btn btn-prim flex-1" onClick={alCerrar}>{t('admin.clave.entregada')}</button>
      </div>
    </div>
  )
}

function Campo({ id, etiqueta, ayuda, children }: { id: string; etiqueta: string; ayuda?: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="apagado">{etiqueta}</label>
      {children}
      {ayuda && <span className="text-[13px] text-g600">{ayuda}</span>}
    </div>
  )
}

function SelectorBase({ rol, valor, alCambiar }: { rol: Rol; valor: BaseLinea | null; alCambiar: (b: BaseLinea | null) => void }) {
  const { t } = useTranslation()
  const bases = BASES_DE_ROL[rol]
  if (bases.length === 0) return null
  return (
    <Campo id="persona-base" etiqueta={t('admin.personas.base')}>
      <select id="persona-base" className="campo" value={valor ?? ''} onChange={(e) => alCambiar((e.target.value || null) as BaseLinea | null)}>
        <option value="">{t('admin.personas.eligeBase')}</option>
        {bases.map((b) => <option key={b} value={b}>{nombreBase(b)}</option>)}
      </select>
    </Campo>
  )
}

function SelectorIdioma({ valor, alCambiar }: { valor: string; alCambiar: (i: string) => void }) {
  const { t } = useTranslation()
  return (
    <Campo id="persona-idioma" etiqueta={t('ingreso.idioma')}>
      <select id="persona-idioma" className="campo" value={valor} onChange={(e) => alCambiar(e.target.value)}>
        {IDIOMAS.map((i) => <option key={i.id} value={i.id}>{i.etiqueta}</option>)}
      </select>
    </Campo>
  )
}

function Nueva({ alCrear, alCancelar }: { alCrear: (c: ClaveTemporal) => void; alCancelar: () => void }) {
  const { t } = useTranslation()
  const crear = useCrearUsuario()
  const [usuario, setUsuario] = useState('')
  const [nombre, setNombre] = useState('')
  const [iniciales, setIniciales] = useState('')
  const [rol, setRol] = useState<Rol>('Operario')
  const [base, setBase] = useState<BaseLinea | null>(null)
  const [puesto, setPuesto] = useState('')
  const [idioma, setIdioma] = useState('es')

  const elegirRol = (r: Rol) => {
    setRol(r)
    const bases = BASES_DE_ROL[r]
    setBase(bases.length === 1 ? bases[0] : null)
  }
  const enviar = (e: FormEvent) => {
    e.preventDefault()
    crear.mutate({ usuario, nombre, iniciales, rol, base, puesto: puesto.trim() || null, idioma }, { onSuccess: alCrear })
  }

  return (
    <form onSubmit={enviar} className="flex flex-col gap-3 border border-negro p-4">
      <h2 className="text-[17px] font-extrabold">{t('admin.personas.nuevaTitulo')}</h2>
      <Campo id="persona-usuario" etiqueta={t('ingreso.usuario')} ayuda={t('admin.personas.ayudaUsuario')}>
        <input id="persona-usuario" className="campo" value={usuario} onChange={(e) => setUsuario(e.target.value.toLowerCase())} autoCapitalize="none" spellCheck={false} required />
      </Campo>
      <Campo id="persona-nombre" etiqueta={t('admin.personas.nombre')}>
        <input id="persona-nombre" className="campo" value={nombre} onChange={(e) => setNombre(e.target.value)} required />
      </Campo>
      <Campo id="persona-iniciales" etiqueta={t('admin.personas.iniciales')} ayuda={t('admin.personas.ayudaIniciales')}>
        <input id="persona-iniciales" className="campo" value={iniciales} maxLength={4} onChange={(e) => setIniciales(e.target.value.toUpperCase())} required />
      </Campo>
      <Campo id="persona-rol" etiqueta={t('admin.personas.rol')} ayuda={t('admin.personas.ayudaRol')}>
        <select id="persona-rol" className="campo" value={rol} onChange={(e) => elegirRol(e.target.value as Rol)}>
          {ROLES.map((r) => <option key={r} value={r}>{t(`roles.${r}`)}</option>)}
        </select>
      </Campo>
      <SelectorBase rol={rol} valor={base} alCambiar={setBase} />
      <Campo id="persona-puesto" etiqueta={rol === 'Recuperador' ? t('admin.personas.puestoSello') : t('admin.personas.puesto')}
        ayuda={rol === 'Recuperador' ? t('admin.personas.ayudaPuestoSello') : undefined}>
        <input id="persona-puesto" className="campo" value={puesto} onChange={(e) => setPuesto(rol === 'Recuperador' ? e.target.value.toUpperCase() : e.target.value)}
          required={rol === 'Recuperador'} />
      </Campo>
      <SelectorIdioma valor={idioma} alCambiar={setIdioma} />
      <MensajeError error={crear.error} />
      <div className="flex gap-2">
        <button type="button" className="btn flex-1" onClick={alCancelar}>{t('comun.cancelar')}</button>
        <button className="btn btn-prim flex-1" disabled={crear.isPending} aria-busy={crear.isPending}>{t('admin.personas.crear')}</button>
      </div>
    </form>
  )
}

function Ficha({ persona, alClave }: { persona: UsuarioAdmin; alClave: (c: ClaveTemporal) => void }) {
  const { t } = useTranslation()
  const editar = useEditarUsuario()
  const restablecer = useRestablecerClave()
  const cerrarSesiones = useCerrarSesionesDe()
  const desactivar = useDesactivarUsuario()
  const activar = useActivarUsuario()
  const [nombre, setNombre] = useState(persona.nombre)
  const [base, setBase] = useState<BaseLinea | null>(persona.base ?? null)
  const [puesto, setPuesto] = useState(persona.puesto ?? '')
  const [idioma, setIdioma] = useState(persona.idioma)
  const cambio = nombre !== persona.nombre || base !== (persona.base ?? null) || puesto !== (persona.puesto ?? '') || idioma !== persona.idioma
  const ocupado = editar.isPending || restablecer.isPending || cerrarSesiones.isPending || desactivar.isPending || activar.isPending
  const error = editar.error ?? restablecer.error ?? cerrarSesiones.error ?? desactivar.error ?? activar.error

  const guardar = (e: FormEvent) => {
    e.preventDefault()
    editar.mutate({ usuario: persona.usuario, nombre, base, puesto: puesto.trim() || null, idioma })
  }

  return (
    <div className="flex flex-col gap-3 border border-negro p-4">
      <div>
        <h2 className="text-[20px] leading-tight font-extrabold">{persona.nombre}</h2>
        <div className="text-[13px] text-g600">{persona.usuario} · {t(`roles.${persona.rol}`)} · {t('admin.personas.inicialesValor', { iniciales: persona.iniciales })}
          {persona.sello && <> · {t('admin.personas.sello', { sello: persona.sello })}</>}</div>
        <div className="text-[13px] text-g600">
          {persona.ultimoIngreso ? t('admin.personas.ultimoIngreso', { cuando: cuando(persona.ultimoIngreso) }) : t('admin.personas.nuncaEntro')}
        </div>
      </div>
      {!persona.activo && <div className="caja caja-gris text-sm">{t('admin.personas.cuentaInactiva')}</div>}

      <form onSubmit={guardar} className="flex flex-col gap-3">
        <Campo id="persona-nombre" etiqueta={t('admin.personas.nombre')}>
          <input id="persona-nombre" className="campo" value={nombre} onChange={(e) => setNombre(e.target.value)} required />
        </Campo>
        <SelectorBase rol={persona.rol} valor={base} alCambiar={setBase} />
        <Campo id="persona-puesto" etiqueta={persona.rol === 'Recuperador' ? t('admin.personas.puestoSello') : t('admin.personas.puesto')}
          ayuda={persona.rol === 'Recuperador' ? t('admin.personas.ayudaPuestoSello') : undefined}>
          <input id="persona-puesto" className="campo" value={puesto} onChange={(e) => setPuesto(persona.rol === 'Recuperador' ? e.target.value.toUpperCase() : e.target.value)} />
        </Campo>
        <SelectorIdioma valor={idioma} alCambiar={setIdioma} />
        <button className="btn btn-prim w-full" disabled={!cambio || ocupado}>{t('admin.personas.guardar')}</button>
      </form>
      <p className="text-[13px] text-g600">{t('admin.personas.fijos')}</p>

      <MensajeError error={error} />
      {persona.activo && (
        <>
          <Confirmar boton={<><KeyRound aria-hidden /> {t('admin.personas.restablecer')}</>} ocupado={ocupado}
            aviso={<Trans t={t} i18nKey="admin.personas.avisoRestablecer" values={{ nombre: persona.nombre }} components={{ b: <b /> }} />}
            alConfirmar={() => restablecer.mutate(persona.usuario, { onSuccess: alClave })} />
          <Confirmar boton={t('admin.personas.cerrarSesiones', { count: persona.sesionesAbiertas })} ocupado={ocupado || persona.sesionesAbiertas === 0}
            aviso={t('admin.personas.avisoCerrarSesiones', { count: persona.sesionesAbiertas, nombre: persona.nombre })}
            alConfirmar={() => cerrarSesiones.mutate(persona.usuario)} />
          <Confirmar peligro boton={t('admin.personas.desactivar')} ocupado={ocupado}
            aviso={<Trans t={t} i18nKey="admin.personas.avisoDesactivar" values={{ nombre: persona.nombre }} components={{ b: <b /> }} />}
            alConfirmar={() => desactivar.mutate(persona.usuario)} />
        </>
      )}
      {!persona.activo && <button className="btn w-full" disabled={ocupado} onClick={() => activar.mutate(persona.usuario)}>{t('admin.personas.activar')}</button>}
    </div>
  )
}
