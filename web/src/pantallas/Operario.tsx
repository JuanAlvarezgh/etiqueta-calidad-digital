import { Bell, Car, House, ScanLine } from 'lucide-react'
import { useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Route, Routes, useLocation, useNavigate, useParams, useSearchParams } from 'react-router'
import { useCarro, useLlamar, useMisLlamados, useRegistrarDefecto, type BaseLinea } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { LISTA_PROBLEMAS, useLista } from '@/api/catalogos'
import { SISTEMAS, pieza, usaDibujo } from '@/catalogo'
import { CampoDescripcion, Chip, PistaDelLote, TarjetaCarro } from '@/componentes/Carro'
import { esAbierto, nombreBase } from '@/componentes/formato'
import { Cuadricula, MapaPiezas } from '@/componentes/MapaPiezas'
import { Cargando, Marco, MensajeError, type ItemNav } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { useAbrirCarro } from '@/escaneo/useAbrirCarro'
import { tc } from '@/i18n/textos'
import { useSinRed } from '@/sinred/contexto'
import { GuardadoLocal } from '@/sinred/envio'
import type { Sesion } from '@/sesion/sesion'
import { leerLocal } from '@/util/dispositivo'
import { horaPlanta } from '@/util/hora'

// El texto del llamado se guarda en español (catálogo): cada pantalla lo muestra en su idioma.
const TEXTO_LLAMADO = 'llamado desde la línea'

// Celular del operario. Reportar es opcional y nuevo: hoy el operario no documenta nada en la hoja.
export function Operario({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const base = (sesion.base ?? 'Soldadura') as BaseLinea
  const ultimo = leerLocal('ultimoCarro')
  const nav: ItemNav[] = [
    { a: '/operario', texto: t('nav.inicio'), icono: House, fin: true },
    { a: '/operario/escanear', texto: t('nav.escanear'), icono: ScanLine },
    { a: '/operario/llamar', texto: t('nav.llamar'), icono: Bell },
    { a: ultimo ? `/operario/carro/${ultimo}` : '/operario/escanear', texto: t('nav.carro'), icono: Car },
  ]
  return (
    <Marco sesion={sesion} titulo={nombreBase(base)} conexion={conexion} nav={nav}>
      <Routes>
        <Route index element={<Inicio />} />
        <Route path="escanear" element={<Escanear />} />
        <Route path="carro/:cabina" element={<CarroOperario base={base} />} />
        <Route path="carro/:cabina/problema" element={<Problema base={base} />} />
        <Route path="enviado" element={<Enviado base={base} />} />
        <Route path="llamar" element={<Llamar sesion={sesion} base={base} />} />
      </Routes>
    </Marco>
  )
}

function Inicio() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const mios = useMisLlamados()
  return (
    <>
      <h1 className="titulo">{t('operario.vePregunta')}</h1>
      <p className="apagado -mt-2">{t('operario.escaneeSinTocar')}</p>
      <button className="btn btn-prim btn-grande w-full" onClick={() => ir('/operario/escanear')}><ScanLine aria-hidden /> {t('comun.escanearTarjeta')}</button>
      <button className="btn btn-peligro w-full" onClick={() => ir('/operario/llamar')}><Bell aria-hidden /> {t('operario.llamarSupervisor')}</button>
      <h2 className="mt-1.5 text-[17px] font-extrabold">{t('operario.misReportes')}</h2>
      <div className="flex flex-col border-t border-g300">
        {mios.data?.length === 0 && <div className="apagado py-3">{t('operario.sinReportes')}</div>}
        {mios.data?.map((l) => (
          <div key={l.id} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3">
            <div className="min-w-0 flex-1">
              <b className="block truncate text-[15px]"><span className="codigo">{l.cabina ?? t('operario.sinCarro')}</span> · {tc(l.texto)}</b>
              <span className="text-[13px] text-g600">
                {horaPlanta(l.hora)}{l.estado === 'Atendido' && l.atendio ? ` · ${t('linea.atendioA', { nombre: l.atendio, hora: horaPlanta(l.horaAtencion ?? l.hora) })}` : ''}
              </span>
            </div>
            {l.estado === 'Atendido' ? <Chip tono="verde">{t('operario.atendido')}</Chip> : <Chip tono="ambar">{t('linea.esperando')}</Chip>}
          </div>
        ))}
      </div>
    </>
  )
}

function Escanear() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const { abrir, leer } = useAbrirCarro((cabina) => `/operario/carro/${cabina}`)
  return (
    <>
      <Escaner alLeer={abrir} ocupado={leer.isPending} />
      <MensajeError error={leer.error} />
      <button className="btn w-full" onClick={() => ir('/operario')}>{t('comun.cancelar')}</button>
    </>
  )
}

function CarroOperario({ base }: { base: BaseLinea }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const carro = useCarro(cabina)
  if (carro.isPending) return <Cargando />
  if (!carro.data) return <MensajeError error={carro.error} />
  const c = carro.data
  const abiertos = c.defectos.filter((d) => esAbierto(d.estado))
  const dePieza = usaDibujo(base)
  return (
    <>
      <TarjetaCarro carro={c} extra={abiertos.length
        ? <Chip tono="rojo">{t('carro.pendientes', { count: abiertos.length })}</Chip>
        : <Chip tono="verde">{t('carro.sinPendientes')}</Chip>} />
      <PistaDelLote cabina={cabina} />
      {dePieza ? (
        <>
          <h2 className="text-[17px] font-extrabold">{t('operario.toquePieza')}</h2>
          <MapaPiezas marcas={abiertos.filter((d) => d.base === base).map((d) => d.pieza)}
            alTocar={(p) => ir(`/operario/carro/${cabina}/problema?pieza=${p}`)} />
        </>
      ) : (
        <>
          <h2 className="text-[17px] font-extrabold">{t('operario.toqueSistema')}</h2>
          <div className="grid grid-cols-2 gap-2">
            {SISTEMAS.map(([s]) => {
              const pend = abiertos.some((d) => d.sistema === s)
              return (
                <button key={s} className={`flex min-h-14 flex-col justify-center border px-2.5 py-2 text-left text-sm font-bold ${pend ? 'border-rojo' : 'border-g400'}`}
                  onClick={() => ir(`/operario/carro/${cabina}/problema?sistema=${encodeURIComponent(s)}`)}>
                  {tc(s)}{pend && <small className="text-[11px] font-semibold text-rojo">{t('estados.Pendiente')}</small>}
                </button>
              )
            })}
          </div>
        </>
      )}
    </>
  )
}

function Problema({ base }: { base: BaseLinea }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const [buscar] = useSearchParams()
  const ir = useNavigate()
  const registrar = useRegistrarDefecto()
  const [problema, setProblema] = useState<string | null>(null)
  const [celda, setCelda] = useState<string | null>(null)
  const [descripcion, setDescripcion] = useState('')
  const lista = useLista(LISTA_PROBLEMAS[base === 'ControlesFinales' ? 'Ensamble' : base])
  const codigoPieza = buscar.get('pieza')
  const sistema = buscar.get('sistema')
  const que = sistema ? tc(sistema) : pieza(codigoPieza) ? `${codigoPieza} · ${tc(pieza(codigoPieza)!.nombre)}` : null
  if (!que) return <button className="btn btn-prim" onClick={() => ir(`/operario/carro/${cabina}`)}>{t('operario.primeroPieza')}</button>

  const enviar = () => problema && registrar.mutate(
    { cabina, base, pieza: codigoPieza ?? undefined, celda: celda ?? undefined, sistema: sistema ?? undefined, problema, descripcion },
    {
      onSuccess: () => ir('/operario/enviado', { state: { cabina, hora: new Date().toISOString() } }),
      onError: (e) => { if (e instanceof GuardadoLocal) ir('/operario/enviado', { state: { cabina, hora: new Date().toISOString(), local: true } }) },
    })

  return (
    <>
      <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir(`/operario/carro/${cabina}`)}>‹ {cabina}</button>
      <div><div className="apagado">{t('operario.seleccionado')}</div><h1 className="titulo">{que}</h1></div>
      <div className="flex flex-col gap-2">
        {lista.map((p) => (
          <button key={p} onClick={() => setProblema(p)} aria-pressed={problema === p}
            className={`min-h-13 border p-3.5 text-left font-semibold ${problema === p ? 'border-negro bg-amarillo font-extrabold' : 'border-g400 bg-blanco'}`}>{tc(p)}</button>
        ))}
      </div>
      {codigoPieza && (
        <details>
          <summary className="apagado cursor-pointer py-2">{t('operario.precisarCelda')}</summary>
          <Cuadricula seleccionada={celda} alElegir={(v) => setCelda(v === celda ? null : v)} />
        </details>
      )}
      <CampoDescripcion valor={descripcion} alCambiar={setDescripcion} />
      <MensajeError error={registrar.error} />
      <button className="btn btn-prim btn-grande w-full" disabled={!problema || registrar.isPending} aria-busy={registrar.isPending} onClick={enviar}>{t('comun.enviar')}</button>
    </>
  )
}

function Enviado({ base }: { base: BaseLinea }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const { state } = useLocation() as { state: { cabina: string; hora: string; local?: boolean } | null }
  return (
    <>
      {state?.local ? (
        <div className="border-2 border-ambar p-3.5 text-center font-extrabold text-ambar">
          <span className="block text-2xl leading-tight">{t('operario.guardadoCelular')}</span>
          {t('operario.guardadoDetalle', { hora: horaPlanta(state.hora) })}
        </div>
      ) : (
        <div className="border-2 border-verde p-3.5 text-center font-extrabold text-verde">
          <span className="block text-2xl leading-tight">{t('operario.enviado')}</span>
          {state?.hora ? `${horaPlanta(state.hora)} · ` : ''}{t('operario.avisado', { base: nombreBase(base) })}
        </div>
      )}
      <p className="apagado">{t('operario.cuandoAtiendan')}</p>
      {state?.cabina && <button className="btn w-full" onClick={() => ir(`/operario/carro/${state.cabina}`)}>{t('operario.otroProblema', { cabina: state.cabina })}</button>}
      <button className="btn btn-prim w-full" onClick={() => ir('/operario')}>{t('comun.listo')}</button>
    </>
  )
}

function Llamar({ sesion, base }: { sesion: Sesion; base: BaseLinea }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const llamar = useLlamar()
  const mios = useMisLlamados()
  const { pendientes } = useSinRed()
  // Un solo llamado por toque: el botón se bloquea en el mismo instante, haya red o no. Si ya hay un llamado
  // guardado en el teléfono sin enviar (aunque la persona haya salido y vuelto), tampoco deja llamar otra vez.
  const [toque, setToque] = useState<string | null>(null)
  const enCola = pendientes.find((p) => p.accion === 'llamado' && p.estado === 'pendiente')
  const tocado = toque ?? enCola?.creado ?? null
  const ultimo = leerLocal('ultimoCarro') ?? undefined
  const lugar = [nombreBase(base), tc(sesion.puesto)].filter(Boolean).join(' · ')
  // El id del llamado es el del evento: así se encuentra después de enviado, venga de la red o de la cola.
  const idLlamado = llamar.data?.id ?? (llamar.error instanceof GuardadoLocal ? llamar.error.eventoId : undefined) ?? enCola?.eventoId
  const delServidor = idLlamado ? mios.data?.find((l) => l.id === idLlamado) : undefined
  const sinRed = !!enCola || (llamar.error instanceof GuardadoLocal && !delServidor)
  const atendido = delServidor?.estado === 'Atendido' && delServidor.atendio ? delServidor : null
  const llamarYa = () => { setToque(new Date().toISOString()); llamar.mutate({ cabina: ultimo, texto: TEXTO_LLAMADO }) }
  return (
    <>
      <h1 className="titulo">{tocado ? (sinRed ? t('linea.llamadoGuardadoTitulo') : t('linea.llamadoRecibido')) : t('operario.llamarSupervisor')}</h1>
      <p className="apagado -mt-2">
        {t('operario.llamarDonde', { lugar })} {ultimo ? t('operario.llamarConCarro', { cabina: ultimo }) : t('operario.llamarSinCarro')}
      </p>
      {atendido && (
        <div role="status" className="caja caja-ok">
          <b className="block text-lg">{t('linea.vaEnCamino', { nombre: atendido.atendio })}</b>
          <span className="text-sm">{t('linea.atendioA', { nombre: atendido.atendio, hora: horaPlanta(atendido.horaAtencion ?? atendido.hora) })}</span>
        </div>
      )}
      {tocado && !atendido && !sinRed && (
        <div role="status" className="caja caja-ok">
          {llamar.isPending ? <b>{t('linea.enviando')}</b> : <Trans t={t} i18nKey="operario.llamadoEnviado" components={{ b: <b /> }} />}
          <span className="mt-1 block text-sm">{t('linea.enviadoA', { hora: horaPlanta(tocado) })}</span>
        </div>
      )}
      {sinRed && (
        <div role="status" className="caja caja-aviso">
          <b className="block">{t('comun.sinConexion')}</b>
          <span className="text-sm">{t('linea.llamadoGuardado')}</span>
        </div>
      )}
      {/* Solo se vuelve a habilitar si el servidor rechazó el llamado; guardado sin red cuenta como hecho. */}
      <button className="btn btn-peligro btn-grande w-full" disabled={!!tocado && (!llamar.isError || sinRed)} onClick={llamarYa}>
        <Bell aria-hidden /> {tocado && (!llamar.isError || sinRed) ? (sinRed ? t('linea.seEnviaAlVolver') : t('linea.yaLlamaste')) : t('operario.llamarAhora')}
      </button>
      {llamar.error && !sinRed && <MensajeError error={llamar.error} />}
      <button className="btn w-full" onClick={() => ir('/operario')}>{tocado ? t('comun.volver') : t('comun.cancelar')}</button>
    </>
  )
}
