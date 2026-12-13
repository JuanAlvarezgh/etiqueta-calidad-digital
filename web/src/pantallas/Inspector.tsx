import { Check, ScanLine } from 'lucide-react'
import { useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Route, Routes, useLocation, useNavigate, useParams } from 'react-router'
import {
  useAccionDefecto, useAtenderLlamado, useCarro, useCarrosEnBase, useColaValidacion, useConfirmarChasis, useDarVoBo,
  useLlamados, useRegistrarDefecto, type BaseLinea, type Carro, type Defecto, type Recuadro,
} from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { LISTA_PROBLEMAS, useLista } from '@/api/catalogos'
import { SISTEMAS, pieza, usaDibujo } from '@/catalogo'
import { CampoDescripcion, Chip, ChipEstado, Descripcion, PistaDelLote, Sellos, TarjetaCarro } from '@/componentes/Carro'
import { HojaSeguro } from '@/componentes/Seguro'
import { useSeguro } from '@/componentes/seguroPedido'
import { esAbierto, nombreBase, nombreDefecto, nombreUbicacion } from '@/componentes/formato'
import { useDestello } from '@/componentes/destelloContexto'
import { Cuadricula, LeyendaMapa, MapaPiezas } from '@/componentes/MapaPiezas'
import { Cargando, Marco, MensajeError } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { useAbrirCarro } from '@/escaneo/useAbrirCarro'
import { pendienteDe, useSinRed } from '@/sinred/contexto'
import { GuardadoLocal } from '@/sinred/envio'
import { useLectorTeclado } from '@/escaneo/useLectorTeclado'
import { tc, textoDe } from '@/i18n/textos'
import type { Sesion } from '@/sesion/sesion'
import { horaPlanta, useAhora } from '@/util/hora'

const minutosDesde = (hora: string, ahora: Date) => Math.max(0, Math.round((ahora.getTime() - new Date(hora).getTime()) / 60_000))

const RECUADRO_BASE: Partial<Record<BaseLinea, Recuadro>> ={ Soldadura: 'Soldadura', Pintura: 'Pintura', Ensamble: 'Ensamble', Madc: 'Madc' }

// Inspector de calidad («checkman»): registra donde hoy pega el sticker y valida con su sello cuadrado.
export function Inspector({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const base = (sesion.base ?? 'Soldadura') as BaseLinea
  const llamados = useLlamados(base)
  const { abrir, leer } = useAbrirCarro((cabina) => `/inspector/carro/${cabina}`)
  // En el PC del puesto, el lector USB abre el carro desde cualquier pantalla.
  const { pathname } = useLocation()
  useLectorTeclado((tarjeta) => abrir(tarjeta), !pathname.endsWith('/escanear'))
  // El aviso de llamados vive en la banda roja del inicio; fuera del inicio, un chip lo recuerda.
  const n = llamados.data?.length ?? 0
  const enInicio = pathname === '/inspector' || pathname === '/inspector/'
  return (
    <Marco sesion={sesion} titulo={t('inspector.titulo', { base: nombreBase(base) })} conexion={conexion} ancho="tableta"
      extra={n > 0 && !enInicio ? <Chip tono="rojo">{t('inspector.llamados', { count: n })}</Chip> : undefined}>
      <MensajeError error={leer.error} />
      <Routes>
        <Route index element={<Inicio base={base} />} />
        <Route path="escanear" element={<Escanear />} />
        <Route path="carro/:cabina" element={<CarroInspector base={base} iniciales={sesion.iniciales} />} />
        <Route path="carro/:cabina/registrar" element={<Registrar base={base} />} />
      </Routes>
    </Marco>
  )
}

function Inicio({ base }: { base: BaseLinea }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const porValidar = useColaValidacion(base)
  const llamados = useLlamados(base)
  const carros = useCarrosEnBase(base)
  const atender = useAtenderLlamado()
  const ahora = useAhora()
  const [verTodos, setVerTodos] = useState(false)
  const [verLlamados, setVerLlamados] = useState(false)
  const conPendientes = carros.data?.filter((c) => c.abiertos) ?? []
  const limpios = carros.data?.filter((c) => !c.abiertos) ?? []
  return (
    <div className="flex flex-col gap-5">
      {/* El llamado no es una fila más: banda roja arriba, con los minutos que lleva esperando. */}
      {!!llamados.data?.length && <div className="flex flex-col gap-1.5">{(verLlamados ? llamados.data : llamados.data.slice(0, 2)).map((l) => (
        <div key={l.id} role="alert" className="flex items-center gap-3 bg-rojo px-4 py-3 text-blanco">
          <button className="min-w-0 flex-1 text-left leading-snug" onClick={() => l.cabina && ir(`/inspector/carro/${l.cabina}`)}>
            <b className="block text-[16px]">{t('linea.llamadoDe', { lugar: l.puesto ? tc(l.puesto) : t('inspector.linea') })} · {t('linea.espera', { min: minutosDesde(l.hora, ahora) })}</b>
            <span className="text-[13px]">{l.cabina ? <>{t('carro.cabina', { cabina: '' })}<span className="codigo">{l.cabina}</span> · </> : ''}{l.creador} · {tc(l.texto)}</span>
          </button>
          <button className="btn min-h-12 shrink-0 border-blanco bg-blanco px-4 py-1.5 font-extrabold text-rojo" disabled={atender.isPending} aria-busy={atender.isPending} onClick={() => atender.mutate(l.id)}>{t('comun.atender')}</button>
        </div>
      ))}
        {llamados.data.length > 2 && (
          <button className="btn w-full border-rojo font-extrabold text-rojo" onClick={() => setVerLlamados((x) => !x)} aria-expanded={verLlamados}>
            {verLlamados ? t('comun.ocultar') : t('linea.masLlamados', { count: llamados.data.length - 2 })}
          </button>
        )}
      </div>}
      <MensajeError error={atender.error} />
    <div className="grid items-start gap-5 md:grid-cols-[1.05fr_1fr]">
      <div className="flex flex-col gap-3.5">
        <h1 className="titulo">{t('inspector.porValidar')}</h1>
        {porValidar.data?.length ? (
          <div className="flex flex-col border-t border-g300">
            {porValidar.data.map((d) => (
              <button key={d.defectoId} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100"
                onClick={() => ir(`/inspector/carro/${d.cabina}`)}>
                <div className="min-w-0 flex-1"><b className="block text-[15px]">{t('carro.cabina', { cabina: d.cabina })} · {tc(d.donde)} · {tc(d.problema)}</b>
                  <span className="text-[13px] text-g600">{t('inspector.recuperadoA', { hora: horaPlanta(d.hora) })}</span></div>
                <Sellos recuperacion={d.sello} />
              </button>
            ))}
          </div>
        ) : <div className="caja caja-gris">{t('inspector.sinPorValidar')}</div>}

        {!llamados.data?.length && <div className="caja caja-gris">{t('inspector.sinLlamados')}</div>}
        <button className="btn btn-prim btn-grande w-full" onClick={() => ir('/inspector/escanear')}><ScanLine aria-hidden /> {t('comun.escanearCarro')}</button>
      </div>

      <div>
        <h2 className="text-[17px] font-extrabold">{t('inspector.carrosEn', { base: nombreBase(base) })}</h2>
        <div className="mt-2 flex flex-col border-t border-g300">
          {carros.data?.length === 0 && <div className="apagado py-3">{t('inspector.sinCarros')}</div>}
          {/* Primero los que tienen algo pendiente; los limpios quedan contados y a un toque. */}
          {[...conPendientes, ...(verTodos ? limpios : [])].map((c) => (
            <button key={c.cabina} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100"
              onClick={() => ir(`/inspector/carro/${c.cabina}`)}>
              <div className="min-w-0 flex-1"><b className="block text-[15px]">{t('carro.cabina', { cabina: '' })}<span className="codigo">{c.cabina}</span></b>
                <span className="text-[13px] text-g600">{tc(c.modelo)} · {tc(c.color)} · {nombreUbicacion(c.ubicacion)}</span></div>
              {c.abiertos ? <Chip tono="rojo">{t('inspector.sinValidar', { count: c.abiertos })}</Chip> : <Chip tono="verde">{t('carro.sinPendientes')}</Chip>}
            </button>
          ))}
          {limpios.length > 0 && (
            <button className="btn mt-2 w-full" onClick={() => setVerTodos((x) => !x)} aria-expanded={verTodos}>
              {verTodos ? t('linea.ocultarLimpios') : t('linea.verLimpios', { count: limpios.length })}
            </button>
          )}
        </div>
      </div>
    </div>
    </div>
  )
}

function Escanear() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const { abrir, leer } = useAbrirCarro((cabina) => `/inspector/carro/${cabina}`)
  return (
    <div className="mx-auto flex w-full max-w-[420px] flex-col gap-3">
      <Escaner ocupado={leer.isPending} alLeer={abrir} />
      <MensajeError error={leer.error} />
      <button className="btn w-full" onClick={() => ir('/inspector')}>{t('comun.cancelar')}</button>
    </div>
  )
}

// Lo que ve el inspector de un carro: los defectos de su base y los que llegaron pendientes de otras
// bases mientras el carro está aquí (los valida el inspector de la base donde está el carro).
const defectosQueVe = (c: Carro, base: BaseLinea) =>
  c.defectos.filter((d) => d.base === base || (c.baseActual === base && esAbierto(d.estado)))

function CarroInspector({ base, iniciales }: { base: BaseLinea; iniciales: string }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const carro = useCarro(cabina)
  const accion = useAccionDefecto()
  const voBo = useDarVoBo()
  const chasis = useConfirmarChasis()
  const destello = useDestello()
  const [rechazando, setRechazando] = useState<string | null>(null)
  const { pendientes } = useSinRed()
  const seguro = useSeguro()
  if (carro.isPending) return <Cargando />
  if (!carro.data) return <MensajeError error={carro.error} />

  const c = carro.data
  const defs = defectosQueVe(c, base)
  const abiertos = defs.filter((d) => esAbierto(d.estado))
  const validados = defs.filter((d) => d.estado === 'Validado')
  const recuadro = RECUADRO_BASE[base]
  const vb = recuadro ? c.voBos.find((v) => v.recuadro === recuadro) : undefined
  const faltaChasis = base === 'Pintura' && !c.chasisConfirmado

  const validar = (d: Defecto) => accion.mutate({ id: d.id, accion: 'validar', cabina, descripcion: nombreDefecto(d) }, {
    onSuccess: () => destello.mostrar(t('inspector.validado', { iniciales }), nombreDefecto(d)),
    onError: (e) => { if (e instanceof GuardadoLocal) destello.mostrar(t('inspector.validadoSinRed', { iniciales }), t('comun.seEnviaAlVolver', { que: nombreDefecto(d) })) },
  })

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.05fr_1fr]">
      <div className="flex flex-col gap-3">
        <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/inspector')}>‹ {t('nav.inicio')}</button>
        <TarjetaCarro carro={c} extra={<span className="text-[13px] text-g600">{nombreUbicacion(c.ubicacion)}</span>} />
        {base === 'Pintura' && (faltaChasis ? (
          <div className="caja caja-aviso">
            <Trans t={t} i18nKey="inspector.volvioStock" values={{ vin: c.vin.slice(-4) }} components={{ b: <b /> }} />
            <div className="mt-2.5 flex flex-wrap gap-2.5">
              <button className="btn btn-ok flex-1" disabled={chasis.isPending} aria-busy={chasis.isPending} onClick={() => chasis.mutate({ cabina, coincide: true })}><Check aria-hidden /> {t('inspector.coincide')}</button>
              <button className="btn flex-1" disabled={chasis.isPending} aria-busy={chasis.isPending} onClick={() => chasis.mutate({ cabina, coincide: false }, { onSuccess: () => ir('/inspector') })}>{t('inspector.noCoincide')}</button>
            </div>
          </div>
        ) : <div className="caja caja-ok"><Trans t={t} i18nKey="inspector.tarjetaConfirmada" components={{ b: <b /> }} /></div>)}
        <MensajeError error={chasis.error} />
        {/* Lo que el inspector vino a hacer va primero: sus defectos y sus botones. El dibujo, abierto, debajo. */}
        <h2 className="text-[17px] font-extrabold">{t('inspector.defectosDe', { base: nombreBase(base) })}</h2>
        <div className="flex flex-col border-t border-g300">
          {defs.length === 0 && <div className="apagado py-3">{t('inspector.sinDefectos')}</div>}
          {defs.map((d) => (
            <div key={d.id} className="flex flex-wrap items-center gap-2.5 border-b border-g300 px-1 py-3 [&>.btn]:min-h-13 [&>.btn]:flex-1 [&>.btn]:basis-[40%]">
              <div className="min-w-[180px] flex-1">
                <b className="block text-[15px]">{nombreDefecto(d)}</b>
                <Descripcion texto={d.descripcion} />
                <span className="text-[13px] text-g600">{d.base !== base ? `${nombreBase(d.base)} · ` : ''}{d.registradoPor} · {horaPlanta(d.creadoEn)}{d.recuperadoPor ? ` · ${t('inspector.recupero', { nombre: d.recuperadoPor })}` : ''}</span>
              </div>
              <Sellos recuperacion={d.selloRecuperacion} validacion={d.selloValidacion} />
              {pendienteDe(pendientes, d.id) ? (
                <Chip tono="ambar">{t('comun.sinEnviar', { accion: t(`acciones.${pendienteDe(pendientes, d.id)!.accion}`) })}</Chip>
              ) : d.estado === 'Recuperado' ? (
                <>
                  <button className="btn btn-ok min-h-11 px-3 py-1.5" disabled={accion.isPending} aria-busy={accion.isPending} onClick={() => seguro.pedir({
                    detalle: <Trans t={t} i18nKey="inspector.seguroOkDetalle" values={{ iniciales, defecto: nombreDefecto(d) }} components={{ b: <b /> }} />,
                    boton: t('inspector.seguroOk', { iniciales }),
                    accion: () => validar(d),
                  })}>{t('inspector.okSellar')}</button>
                  <button className="btn min-h-12 px-3 py-1.5" disabled={accion.isPending} aria-busy={accion.isPending} onClick={() => setRechazando(d.id)}>NOK</button>
                </>
              ) : d.estado === 'Reportado' && d.base === base ? (
                <>
                  <button className="btn min-h-12 px-3 py-1.5" disabled={accion.isPending || faltaChasis} aria-busy={accion.isPending} onClick={() => accion.mutate({ id: d.id, accion: 'confirmar' })}>{t('acciones.confirmar')}</button>
                  <button className="btn min-h-12 px-3 py-1.5" disabled={accion.isPending} aria-busy={accion.isPending} onClick={() => accion.mutate({ id: d.id, accion: 'descartar', motivo: 'no es un defecto' })}>{t('acciones.descartar')}</button>
                </>
              ) : <ChipEstado estado={d.estado} />}
              {rechazando === d.id && (
                <div className="flex w-full flex-wrap gap-2">
                  {['quedó igual', 'quedó mal recuperado', 'dañó alrededor'].map((m) => (
                    <button key={m} className="btn btn-peligro min-h-11 flex-1 px-3 py-1.5" disabled={accion.isPending} aria-busy={accion.isPending}
                      onClick={() => seguro.pedir({
                        peligro: true,
                        detalle: <Trans t={t} i18nKey="inspector.seguroNokDetalle" values={{ defecto: nombreDefecto(d), motivo: tc(m) }} components={{ b: <b /> }} />,
                        boton: t('inspector.seguroNok'),
                        accion: () => accion.mutate({ id: d.id, accion: 'rechazar', motivo: m }, { onSuccess: () => setRechazando(null) }),
                      })}>NOK: {tc(m)}</button>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
        <MensajeError error={accion.error} />
        <HojaSeguro pedido={seguro.pedido} alCerrar={seguro.cerrar} />
        <button className="btn w-full" disabled={faltaChasis} onClick={() => ir(`/inspector/carro/${cabina}/registrar`)}>{t('inspector.registrarDefecto')}</button>
        {recuadro && (vb?.resultado === 'Ok' ? (
          <div className="border-2 border-verde p-3.5 text-center font-extrabold text-verde">{t('inspector.voboHecho', { base: nombreBase(base), usuario: vb.usuario, hora: horaPlanta(vb.hora) })}</div>
        ) : (
          <>
            <button className="btn btn-ok w-full" disabled={!vb?.habilitado || voBo.isPending} aria-busy={voBo.isPending}
              onClick={() => voBo.mutate({ cabina, recuadro, resultado: 'Ok' }, { onSuccess: () => destello.mostrar(t('inspector.voboDe', { base: nombreBase(base) }), t('carro.cabina', { cabina })) })}>
              <Check aria-hidden /> {t('inspector.darVobo', { base: nombreBase(base) })}
            </button>
            {vb && !vb.habilitado && <div className="apagado">{textoDe(vb.motivo)}</div>}
          </>
        ))}
        <MensajeError error={voBo.error} />
      </div>

      <div className="flex flex-col gap-3">
        <h2 className="text-[17px] font-extrabold">{usaDibujo(base) ? t('linea.dibujoDelCarro') : t('inspector.sistema')}</h2>
        {usaDibujo(base)
          ? <>
              <MapaPiezas marcas={abiertos.map((d) => d.pieza)} validadas={validados.map((d) => d.pieza)} />
              {(abiertos.length > 0 || validados.length > 0) && <LeyendaMapa />}
            </>
          : <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">{SISTEMAS.map(([s]) => {
              const pend = abiertos.some((d) => d.sistema === s)
              return <div key={s} className={`border px-2.5 py-2 text-sm font-bold ${pend ? 'border-rojo text-rojo' : 'border-g300 text-g600'}`}>{tc(s)}</div>
            })}</div>}
        {/* Lo que suele fallar en carros como este: ayuda, pero no le quita espacio al dibujo. Va de último. */}
        <PistaDelLote cabina={cabina} />
      </div>
    </div>
  )
}

function Registrar({ base }: { base: BaseLinea }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const registrar = useRegistrarDefecto()
  const destello = useDestello()
  const [codigo, setCodigo] = useState<string | null>(null)
  const [sistema, setSistema] = useState<string | null>(null)
  const [problema, setProblema] = useState<string | null>(null)
  const [celda, setCelda] = useState<string | null>(null)
  const [descripcion, setDescripcion] = useState('')
  const dibujo = usaDibujo(base)
  // El inspector siempre precisa la celda: es lo que hoy escribe el sticker («LDER 2B»).
  const listo = !!problema && (dibujo ? !!codigo && !!celda : !!sistema)
  const lista = useLista(LISTA_PROBLEMAS[base === 'ControlesFinales' ? 'Ensamble' : base])

  const guardar = () => listo && registrar.mutate(
    { cabina, base, pieza: codigo ?? undefined, celda: celda ?? undefined, sistema: sistema ?? undefined, problema: problema!, descripcion },
    { onSuccess: () => { destello.mostrar(t('inspector.defectoRegistrado'), `${dibujo ? `${codigo} ${celda}` : tc(sistema)} · ${tc(problema)}`); ir(`/inspector/carro/${cabina}`) } })

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.05fr_1fr]">
      <div className="flex flex-col gap-3">
        <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir(`/inspector/carro/${cabina}`)}>‹ {t('carro.cabina', { cabina })}</button>
        {dibujo ? (
          <><h2 className="text-[17px] font-extrabold">{t('inspector.toquePieza')}</h2><MapaPiezas seleccionada={codigo} alTocar={setCodigo} /></>
        ) : (
          <><h2 className="text-[17px] font-extrabold">{t('inspector.sistema')}</h2>
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">{SISTEMAS.map(([s]) => (
              <button key={s} onClick={() => setSistema(s)} aria-pressed={sistema === s}
                className={`min-h-14 border px-2.5 py-2 text-left text-sm font-bold ${sistema === s ? 'border-negro bg-amarillo' : 'border-g400'}`}>{tc(s)}</button>
            ))}</div></>
        )}
      </div>
      <div className="flex flex-col gap-3">
        <h2 className="text-[17px] font-extrabold">{dibujo ? (codigo ? `${codigo} · ${tc(pieza(codigo)?.nombre)}` : t('inspector.eligePieza')) : (sistema ? tc(sistema) : t('inspector.eligeSistema'))}</h2>
        <div className="flex flex-col gap-2">
          {lista.map((p) => (
            <button key={p} onClick={() => setProblema(p)} aria-pressed={problema === p}
              className={`min-h-13 border p-3.5 text-left font-semibold ${problema === p ? 'border-negro bg-amarillo font-extrabold' : 'border-g400 bg-blanco'}`}>{tc(p)}</button>
          ))}
        </div>
        {dibujo && <><div className="apagado">{t('inspector.celda')}</div><Cuadricula seleccionada={celda} alElegir={setCelda} /></>}
        <CampoDescripcion valor={descripcion} alCambiar={setDescripcion} />
        <MensajeError error={registrar.error} />
      </div>
      {/* Lo elegido siempre a la vista, con el botón: con guantes no se pierde qué quedó marcado. */}
      <div className="sticky bottom-0 z-10 -mx-4 -mb-4 flex flex-col gap-2 border-t-2 border-negro bg-blanco px-4 pt-3 pb-[max(1rem,env(safe-area-inset-bottom))] md:col-span-2">
        <div className="flex flex-wrap gap-1.5 text-[13px] font-bold">
          {(dibujo ? [codigo, problema && tc(problema), celda] : [sistema && tc(sistema), problema && tc(problema)]).map((v, i) => (
            <span key={i} className={`border px-2 py-1 ${v ? 'codigo border-negro bg-amarillo text-[#111]' : 'border-g400 text-g600'}`}>
              {v ?? t(`linea.falta.${dibujo ? ['pieza', 'problema', 'celda'][i] : ['sistema', 'problema'][i]}`)}
            </span>
          ))}
        </div>
        <button className="btn btn-prim btn-grande w-full" disabled={!listo || registrar.isPending} aria-busy={registrar.isPending} onClick={guardar}>{t('inspector.registrarDefecto')}</button>
      </div>
    </div>
  )
}
