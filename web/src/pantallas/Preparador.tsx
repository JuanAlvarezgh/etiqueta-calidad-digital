import { Check, LoaderCircle, ScanLine, TriangleAlert, X } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { NavLink, Route, Routes, useSearchParams } from 'react-router'
import { useAsignarTarjeta, useSecuencia, type Asignacion, type CarroSecuencia } from '@/api/consultas'
import { useQuery } from '@tanstack/react-query'
import { api, datos, ErrorApi } from '@/api/cliente'
import type { EstadoConexion } from '@/api/tiempoReal'
import { Chip } from '@/componentes/Carro'
import { useDestello } from '@/componentes/destelloContexto'
import { nombreLote } from '@/componentes/formato'
import { Cargando, Marco, MensajeError } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { useLectorTeclado } from '@/escaneo/useLectorTeclado'
import { fecha as formatoFecha, tc } from '@/i18n/textos'
import type { Sesion } from '@/sesion/sesion'
import { guardarLocal, leerLocal } from '@/util/dispositivo'
import { fechaPlanta, horaPlanta, sumarDias, useAhora } from '@/util/hora'
import { CargarSecuencial } from './CargarSecuencial'

// Base rodante. Se lee la tarjeta y el sistema le asigna el carro que toca en el secuencial del día: nadie escoge.
// En modo manual, la persona elige el carro (reprocesos, carros fuera de orden).
export function Preparador({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const pestana = ({ isActive }: { isActive: boolean }) =>
    `min-h-12 px-4 py-3 font-bold whitespace-nowrap ${isActive ? 'text-negro shadow-[inset_0_-3px_0_var(--color-negro)]' : 'text-g600'}`
  return (
    <Marco sesion={sesion} titulo={t('roles.Preparador')} conexion={conexion} ancho="tableta">
      <nav className="-mx-4 -mt-4 flex overflow-x-auto border-b border-g300 px-4">
        <NavLink to="/preparador" end className={pestana}>{t('preparador.prepararTurno')}</NavLink>
        <NavLink to="/preparador/secuencial" className={pestana}>{t('preparador.secuencial')}</NavLink>
        <NavLink to="/preparador/buzon" className={pestana}>{t('preparador.buzon')}</NavLink>
      </nav>
      <Routes>
        <Route index element={<Preparar />} />
        <Route path="secuencial" element={<CargarSecuencial />} />
        <Route path="buzon" element={<Buzon />} />
      </Routes>
    </Marco>
  )
}

type Modo = 'auto' | 'manual'

// Lo que pasó con la última lectura. Se queda en pantalla hasta la siguiente: no hay que estar mirando en ese instante.
type Resultado =
  | { tipo: 'enviando'; tarjeta: string }
  | { tipo: 'ok'; asignacion: Asignacion }
  | { tipo: 'error'; tarjeta: string; error: unknown; ocupada: boolean }

const OCUPADA = new Set(['tarjeta.yaAsignada'])

function Preparar() {
  const { t } = useTranslation()
  const [buscar] = useSearchParams()
  const [fecha, setFecha] = useState(() => fechaPlanta())
  const [modo, setModo] = useState<Modo>(() => (leerLocal('modoBaseRodante') === 'manual' ? 'manual' : 'auto'))
  const [camara, setCamara] = useState(false)
  const [porElegir, setPorElegir] = useState<string | null>(null)
  const [resultado, setResultado] = useState<Resultado | null>(null)
  const secuencia = useSecuencia(fecha)
  const asignar = useAsignarTarjeta(fecha)
  const destello = useDestello()
  const desdeEnlace = buscar.get('tarjeta')
  const tarjetaEnlace = useQuery({
    queryKey: ['tarjeta', desdeEnlace],
    queryFn: async () => datos(await api.GET('/api/tarjetas/{numero}', { params: { path: { numero: desdeEnlace! } } })),
    enabled: !!desdeEnlace,
  })

  const elegirModo = (m: Modo) => { setModo(m); guardarLocal('modoBaseRodante', m); setPorElegir(null) }

  const enviar = (tarjeta: string, cabina?: string) => {
    if (asignar.isPending) return
    setResultado({ tipo: 'enviando', tarjeta })
    setPorElegir(null)
    asignar.mutate({ tarjeta, cabina }, {
      onSuccess: (a) => {
        setResultado({ tipo: 'ok', asignacion: a })
        destello.mostrar(t('preparador.asignada', { tarjeta: a.tarjeta, cabina: a.cabina }), a.lote ? `${nombreLote(a.lote)} · ${a.lote.version} · ${a.lote.destino}` : undefined, 2500)
      },
      onError: (e) => setResultado({ tipo: 'error', tarjeta, error: e, ocupada: e instanceof ErrorApi && OCUPADA.has(e.mensaje?.codigo ?? '') }),
    })
  }
  const alLeer = (tarjeta: string) => (modo === 'auto' ? enviar(tarjeta) : (setResultado(null), setPorElegir(tarjeta)))
  // En la tableta del puesto, el lector USB asigna sin tocar la pantalla.
  useLectorTeclado(alLeer, !camara)

  const s = secuencia.data
  return (
    <div className="grid items-start gap-5 md:grid-cols-[1fr_1.05fr]">
      <div className="flex flex-col gap-3.5">
        <h1 className="titulo">{t('preparador.tituloDia', { fecha: formatoFecha(`${fecha}T12:00:00-05:00`, { weekday: 'long', day: 'numeric', month: 'long' }) })}</h1>
        <SelectorFecha fecha={fecha} alCambiar={(f) => { setFecha(f); setResultado(null); setPorElegir(null) }} />

        <div role="radiogroup" aria-label={t('preparador.modo')} className="grid grid-cols-2 gap-2">
          {(['auto', 'manual'] as const).map((m) => (
            <button key={m} role="radio" aria-checked={modo === m} onClick={() => elegirModo(m)}
              className={`min-h-13 border px-3 py-2 text-left text-sm font-bold ${modo === m ? 'border-negro bg-amarillo' : 'border-g400'}`}>
              {t(`preparador.modos.${m}`)}<span className="block text-xs font-semibold text-g600">{t(`preparador.modos.${m}Detalle`)}</span>
            </button>
          ))}
        </div>

        {/* Si la tarjeta del enlace ya va colgada en un carro, se dice de una vez en cuál, en vez de ofrecer asignarla. */}
        {desdeEnlace && !resultado && !porElegir && tarjetaEnlace.data?.cabina && (
          <div role="status" className="caja caja-aviso">
            <b className="block">{t('linea.tarjetaOcupada', { tarjeta: desdeEnlace, cabina: tarjetaEnlace.data.cabina })}</b>
            <span className="text-sm">{t('linea.tarjetaOcupadaDetalle')}</span>
          </div>
        )}
        {desdeEnlace && !resultado && !porElegir && !tarjetaEnlace.isPending && !tarjetaEnlace.data?.cabina && (
          <button className="btn btn-acento btn-grande w-full" onClick={() => alLeer(desdeEnlace)}>
            {modo === 'auto' ? t('preparador.asignarEnlace', { tarjeta: desdeEnlace }) : t('preparador.elegirPara', { tarjeta: desdeEnlace })}
          </button>
        )}
        {camara
          ? <><Escaner alLeer={(tarjeta) => { setCamara(false); alLeer(tarjeta) }} ocupado={asignar.isPending} />
              <button className="btn w-full" onClick={() => setCamara(false)}>{t('preparador.cerrarCamara')}</button></>
          : <button className="btn btn-prim btn-grande w-full" onClick={() => setCamara(true)}><ScanLine aria-hidden /> {t('preparador.escanearLibre')}</button>}

        {porElegir && s && (
          <ElegirCarro tarjeta={porElegir} carros={s.carros} ocupado={asignar.isPending}
            alElegir={(cabina) => enviar(porElegir, cabina)} alCancelar={() => setPorElegir(null)} />
        )}
        <EstadoAsignacion resultado={resultado} />
        {!resultado && !porElegir && <div className="caja caja-gris">{t(modo === 'auto' ? 'preparador.conLector' : 'preparador.conLectorManual')}</div>}

        {s && (
          <div className="grid grid-cols-2 gap-3">
            <div className="border border-g300 p-3.5">
              <div className="text-4xl leading-none font-extrabold">{s.asignados}<span className="text-xl text-g600"> / {s.total}</span></div>
              <div className="mt-1 text-[13px] text-g600">{t('preparador.asignadosDe')}</div>
            </div>
            <div className="border border-g300 p-3.5">
              <div className="text-4xl leading-none font-extrabold">{s.tarjetasLibres}</div>
              <div className="mt-1 text-[13px] text-g600">{t('preparador.enBuzon')}</div>
            </div>
          </div>
        )}
      </div>

      <div>
        <h2 className="text-[17px] font-extrabold">{t('preparador.secuenciaTitulo')}</h2>
        {secuencia.isPending && <Cargando />}
        <MensajeError error={secuencia.error} />
        {s && !s.haySecuencial && <div className="caja caja-aviso mt-2 text-sm">{t('preparador.sinSecuencial')}</div>}
        {s && <ListaDelDia carros={s.carros} ultima={resultado?.tipo === 'ok' ? resultado.asignacion.cabina : null} />}
      </div>
    </div>
  )
}

function SelectorFecha({ fecha, alCambiar }: { fecha: string; alCambiar: (f: string) => void }) {
  const { t } = useTranslation()
  const hoy = fechaPlanta()
  return (
    <div className="flex flex-wrap items-center gap-2">
      <label htmlFor="fecha-secuencial" className="apagado">{t('preparador.fecha')}</label>
      <input id="fecha-secuencial" type="date" className="campo min-h-11 w-auto py-1.5" value={fecha} onChange={(e) => e.target.value && alCambiar(e.target.value)} />
      {[['hoy', hoy], ['manana', sumarDias(hoy, 1)]].map(([clave, valor]) => (
        <button key={clave} className={`btn min-h-12 px-3 py-1.5 ${fecha === valor ? 'border-negro bg-amarillo' : ''}`} onClick={() => alCambiar(valor)}>{t(`preparador.${clave}`)}</button>
      ))}
    </div>
  )
}

// La confirmación grande de base rodante: dice qué carro tomó la tarjeta y cuándo, y se queda hasta la siguiente lectura.
function EstadoAsignacion({ resultado }: { resultado: Resultado | null }) {
  const { t } = useTranslation()
  const ahora = useAhora(1000)
  if (!resultado) return null
  if (resultado.tipo === 'enviando')
    return (
      <div role="status" className="caja caja-gris flex items-center gap-3">
        <LoaderCircle className="animate-spin" aria-hidden /><b className="text-lg">{t('preparador.asignando', { tarjeta: resultado.tarjeta })}</b>
      </div>
    )
  if (resultado.tipo === 'error') {
    const texto = resultado.error instanceof ErrorApi ? resultado.error.texto : t('comun.sinServidor')
    return (
      <div role="alert" className={`caja ${resultado.ocupada ? 'caja-aviso' : 'caja-alerta'} flex gap-3`}>
        <TriangleAlert className={`mt-0.5 shrink-0 ${resultado.ocupada ? 'text-ambar' : 'text-rojo'}`} aria-hidden />
        <div>
          <div className="text-lg leading-tight font-extrabold">{t(resultado.ocupada ? 'preparador.yaEstaba' : 'preparador.noSeAsigno', { tarjeta: resultado.tarjeta })}</div>
          <div className="mt-1 text-[15px]">{texto}</div>
        </div>
      </div>
    )
  }
  const a = resultado.asignacion
  const segundos = Math.max(0, Math.round((ahora.getTime() - new Date(a.hora).getTime()) / 1000))
  return (
    <div role="status" className="caja caja-ok flex gap-3 border-2">
      <Check className="mt-1 h-9 w-9 shrink-0 text-verde" strokeWidth={3} aria-hidden />
      <div className="min-w-0">
        <div className="apagado">{t('preparador.ultima')} · {segundos < 60 ? t('preparador.haceSegundos', { s: segundos }) : horaPlanta(a.hora)}</div>
        <div className="text-[28px] leading-tight font-extrabold">{t('preparador.asignada', { tarjeta: a.tarjeta, cabina: a.cabina })}</div>
        {a.lote && <div className="text-[17px] font-bold">{nombreLote(a.lote)} · {a.lote.version} · {a.lote.destino}</div>}
        <div className="apagado">{tc(a.modelo)} · {tc(a.color)} · {t('preparador.secuencia', { n: a.secuencia })}</div>
      </div>
    </div>
  )
}

function ElegirCarro({ tarjeta, carros, ocupado, alElegir, alCancelar }: {
  tarjeta: string; carros: CarroSecuencia[]; ocupado: boolean; alElegir: (cabina: string) => void; alCancelar: () => void
}) {
  const { t } = useTranslation()
  const [escrita, setEscrita] = useState('')
  const pendientes = carros.filter((c) => c.estado === 'Pendiente')
  return (
    <div className="caja flex flex-col gap-2.5 border-2 border-negro">
      <div className="flex items-center gap-2">
        <b className="flex-1 text-lg">{t('preparador.elegirPara', { tarjeta })}</b>
        <button className="grid h-11 w-11 place-items-center" aria-label={t('comun.cancelar')} onClick={alCancelar}><X aria-hidden /></button>
      </div>
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (escrita.trim()) alElegir(escrita.trim()) }}>
        <input className="campo min-h-12" inputMode="numeric" placeholder={t('preparador.cabinaEscrita')} aria-label={t('preparador.cabinaEscrita')}
          value={escrita} onChange={(e) => setEscrita(e.target.value)} />
        <button className="btn btn-prim min-h-12 px-4" disabled={ocupado || !escrita.trim()}>{t('preparador.asignarEsta')}</button>
      </form>
      <div className="max-h-72 overflow-y-auto border-t border-g300">
        {pendientes.length === 0 && <div className="apagado py-3">{t('preparador.sinPendientes')}</div>}
        {pendientes.slice(0, 60).map((c) => (
          <button key={c.cabina} disabled={ocupado} onClick={() => alElegir(c.cabina)}
            className="flex min-h-13 w-full items-center gap-3 border-b border-g300 px-1 py-2 text-left hover:bg-g100">
            <b className="w-20 text-[17px]">{c.cabina}</b>
            <span className="flex-1 text-[13px] text-g600">{c.lote ? `${nombreLote(c.lote)} · ${c.lote.version} · ${c.lote.destino}` : tc(c.modelo)}</span>
          </button>
        ))}
      </div>
    </div>
  )
}

// El secuencial completo del día agrupado por lote. Lo asignado no se va: muestra la tarjeta, la hora y quién.
function ListaDelDia({ carros, ultima }: { carros: CarroSecuencia[]; ultima: string | null }) {
  const { t } = useTranslation()
  const recien = useRef<HTMLDivElement | null>(null)
  const grupos = useMemo(() => {
    const g: { clave: string; carros: CarroSecuencia[] }[] = []
    for (const c of carros) {
      const clave = c.lote ? `${c.lote.prefijo} ${c.lote.numero}` : ''
      if (g.length && g[g.length - 1].clave === clave) g[g.length - 1].carros.push(c)
      else g.push({ clave, carros: [c] })
    }
    return g
  }, [carros])
  useEffect(() => { recien.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }) }, [ultima])

  return (
    <div className="mt-2 flex max-h-[70vh] flex-col overflow-y-auto border-t border-g300" data-lista-secuencial>
      {grupos.map(({ clave, carros: delLote }) => {
        const l = delLote[0].lote
        const listos = delLote.filter((c) => c.estado !== 'Pendiente').length
        return (
          <section key={clave || delLote[0].cabina} aria-label={clave}>
            {l && (
              <div className="sticky top-0 z-[1] flex items-center gap-2 border-b border-g300 bg-g100 px-1 py-1.5 text-[13px] font-extrabold">
                <span className="flex-1">{clave} · {l.version} · {l.destino} · {t('comun.turno', { id: l.turno })}</span>
                <span>{listos}/{delLote.length}</span>
              </div>
            )}
            {delLote.map((c) => (
              <div key={c.cabina} ref={c.cabina === ultima ? recien : undefined} data-cabina={c.cabina} data-estado={c.estado}
                style={c.cabina === ultima ? { animation: 'recien-llegado 4s ease-out' } : undefined}
                className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-2.5">
                <div className="min-w-0 flex-1">
                  <b className="block text-[15px]">{t('carro.cabina', { cabina: c.cabina })}{c.lote && <span className="font-semibold text-g600"> · {c.lote.posicion}/{c.lote.cantidad}</span>}</b>
                  <span className="text-[13px] text-g600">
                    {tc(c.modelo)} · {tc(c.color)}{c.asignadaEn ? ` · ${horaPlanta(c.asignadaEn)} · ${c.asignadaPor}` : ''}
                  </span>
                </div>
                {c.estado === 'Pendiente'
                  ? <Chip tono="neutro">{t('estados.Pendiente')}</Chip>
                  : c.estado === 'SalioDeSoldadura'
                    ? <Chip tono="azul">{c.tarjeta} · {t('preparador.salio')}</Chip>
                    : <Chip tono="verde">{c.tarjeta} · {t('preparador.preparada')}</Chip>}
              </div>
            ))}
          </section>
        )
      })}
    </div>
  )
}

function Buzon() {
  const { t } = useTranslation()
  const secuencia = useSecuencia(fechaPlanta())
  const s = secuencia.data
  if (!s) return <Cargando />
  return (
    <>
      <h1 className="titulo">{t('preparador.buzonTitulo')}</h1>
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
        <div className="border border-g300 p-3.5"><div className="text-4xl leading-none font-extrabold">{s.tarjetasLibres}</div><div className="mt-1 text-[13px] text-g600">{t('preparador.libres')}</div></div>
        <div className="border border-g300 p-3.5"><div className="text-4xl leading-none font-extrabold">{s.perdidas.length}</div><div className="mt-1 text-[13px] text-g600">{t('preparador.posiblesPerdidas')}</div></div>
        <div className="border border-g300 p-3.5"><div className="text-4xl leading-none font-extrabold">{s.danadas}</div><div className="mt-1 text-[13px] text-g600">{t('preparador.danadas')}</div></div>
      </div>
      {s.perdidas.map((tarjeta) => (
        <div key={tarjeta.numero} className="caja caja-aviso">
          <b>{tarjeta.ultimaLectura
            ? t('preparador.sinLecturasDesde', { numero: tarjeta.numero, cuando: `${formatoFecha(tarjeta.ultimaLectura, { day: 'numeric', month: 'numeric', year: 'numeric' })} ${horaPlanta(tarjeta.ultimaLectura)}` })
            : t('preparador.sinLecturasAsignacion', { numero: tarjeta.numero })}</b>
          {tarjeta.cabina && <> {t('preparador.asignadaA', { cabina: tarjeta.cabina })}</>} {t('preparador.posiblePerdida')}
        </div>
      ))}
      {s.perdidas.length === 0 && <div className="caja caja-ok">{t('preparador.ningunaPerdida')}</div>}
    </>
  )
}
