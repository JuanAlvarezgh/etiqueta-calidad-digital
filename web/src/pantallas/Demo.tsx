import { useQuery } from '@tanstack/react-query'
import { Check, Copy, Eye, Hand, Monitor, RotateCcw, Smartphone, type LucideIcon } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api, datos } from '@/api/cliente'
import { claves, useActividad, type Actividad } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { CodigoQr } from '@/componentes/CodigoQr'
import { Marco } from '@/componentes/Marco'
import { fecha, tc } from '@/i18n/textos'
import { direccionPublica } from '@/nativo/plataforma'
import type { Sesion } from '@/sesion/sesion'
import { guardarLocal, leerLocal } from '@/util/dispositivo'
import { fechaPlanta } from '@/util/hora'

// Recorrido guiado para comprobar que las pantallas están conectadas: un carro de verdad pasa por Soldadura
// con tres aparatos (este PC, una ventana de incógnito y el celular). Cada paso se marca solo cuando el
// servidor registra la acción, con quién la hizo y desde qué aparato. Sirve para probar y para presentar.

type Aparato = 'incognito' | 'celular'
interface CarroDemo { cabina: string; tarjeta: string }
interface PasoDemo {
  id: 'celular' | 'asignar' | 'defecto' | 'recuperar' | 'validar' | 'sinRed' | 'vobo'
  aparatos: Aparato[]
  usuarios: string[]
  opcional?: boolean
  manual?: boolean
  // La acción que completa el paso, buscada en lo que el servidor registró desde el inicio.
  busca?: (a: Actividad, carro: CarroDemo | null) => boolean
}

const delCarro = (a: Actividad, c: CarroDemo | null) => !!c && a.cabina === c.cabina

const PASOS: PasoDemo[] = [
  { id: 'celular', aparatos: ['celular'], usuarios: ['rgomez'], manual: true },
  { id: 'asignar', aparatos: ['incognito'], usuarios: ['atorres'], busca: (a) => a.tipo === 'asignacion' },
  { id: 'defecto', aparatos: ['incognito'], usuarios: ['mcastro'], busca: (a, c) => a.tipo === 'defecto' && delCarro(a, c) },
  { id: 'recuperar', aparatos: ['celular'], usuarios: ['rgomez'], busca: (a, c) => a.tipo === 'recuperar' && delCarro(a, c) },
  { id: 'validar', aparatos: ['incognito'], usuarios: ['mcastro'], busca: (a, c) => a.tipo === 'validar' && delCarro(a, c) },
  { id: 'sinRed', aparatos: ['incognito', 'celular'], usuarios: ['mcastro', 'rgomez'], opcional: true,
    busca: (a, c) => a.tipo === 'recuperar' && a.diferido && delCarro(a, c) },
  { id: 'vobo', aparatos: ['incognito'], usuarios: ['mcastro'], busca: (a, c) => a.tipo === 'vobo' && delCarro(a, c) },
]

const ICONO_APARATO: Record<Aparato, LucideIcon> = { incognito: Monitor, celular: Smartphone }
const horaExacta = (valor: string) => fecha(valor, { hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })
const esCelular = (aparato: string | null | undefined) => !!aparato && /Android|iPhone|iPad/.test(aparato)

function leerSaltados(): string[] {
  try { return JSON.parse(leerLocal('demoSaltados') ?? '[]') as string[] } catch { return [] }
}

// Texto corto de cada acción, armado en el idioma de quien mira con los datos que guardó el servidor.
function useDescribir() {
  const { t } = useTranslation()
  return (a: Actividad) => {
    const d = (a.datos ?? {}) as Record<string, unknown>
    const texto = (k: string) => (typeof d[k] === 'string' ? (d[k] as string) : '')
    switch (a.tipo) {
      case 'asignacion': return t('demo.acciones.asignacion', { tarjeta: texto('tarjeta') })
      case 'lectura': return texto('tarjeta') ? t('demo.acciones.lectura', { tarjeta: texto('tarjeta') }) : t('demo.acciones.lecturaSinTarjeta')
      case 'defecto': {
        const donde = texto('pieza') ? `${texto('pieza')} ${texto('celda')}`.trim() : tc(texto('sistema'))
        return t('demo.acciones.defecto', { defecto: [donde, tc(texto('problema'))].filter(Boolean).join(' · ') })
      }
      case 'vobo': return t('demo.acciones.vobo', { recuadro: t(`recuadros.${texto('recuadro')}`, { defaultValue: texto('recuadro') }) })
      case 'llamado-atendido': return t('demo.acciones.llamadoAtendido')
      case 'tarjeta-danada': return t('demo.acciones.tarjetaDanada')
      default:
        if (a.tipo.startsWith('admin.')) return t('demo.acciones.admin')
        return t(`demo.acciones.${a.tipo}`, { defaultValue: a.tipo })
    }
  }
}

function ChipAparato({ aparato }: { aparato: string | null | undefined }) {
  const { t } = useTranslation()
  const Icono = esCelular(aparato) ? Smartphone : Monitor
  return (
    <span className="inline-flex items-center gap-1 border border-g300 px-1.5 py-0.5 text-[12px] font-bold whitespace-nowrap">
      <Icono size={13} aria-hidden /> {aparato ?? t('demo.sinAparato')}
    </span>
  )
}

function Copiar({ texto }: { texto: string }) {
  const { t } = useTranslation()
  const [listo, setListo] = useState(false)
  return (
    <button className="btn min-h-12 shrink-0 px-3 py-1.5 text-sm" onClick={() => {
      void navigator.clipboard?.writeText(texto).then(() => { setListo(true); setTimeout(() => setListo(false), 1500) })
    }}>
      {listo ? <Check size={16} aria-hidden /> : <Copy size={16} aria-hidden />} {listo ? t('demo.carro.copiado') : t('demo.carro.copiar')}
    </button>
  )
}

function Preparar({ alEmpezar }: { alEmpezar: () => void }) {
  const { t } = useTranslation()
  const descarga = `${direccionPublica()}/descargar`
  const aparato = (Icono: LucideIcon, titulo: string, texto: string) => (
    <li className="flex gap-3 border border-g300 p-4">
      <Icono className="mt-0.5 shrink-0" aria-hidden />
      <div><b className="block text-[17px]">{titulo}</b><span className="text-[15px] text-g600">{texto}</span></div>
    </li>
  )
  return (
    <div className="flex flex-col gap-5">
      <div>
        <h1 className="titulo">{t('demo.intro.titulo')}</h1>
        <p className="mt-2 max-w-[760px] text-[17px]">{t('demo.intro.explica')}</p>
      </div>
      <div className="grid items-start gap-5 md:grid-cols-[1fr_auto]">
        <div className="flex flex-col gap-3">
          <h2 className="text-[19px] font-extrabold">{t('demo.intro.preparar')}</h2>
          <ol className="flex flex-col gap-2.5">
            {aparato(Monitor, t('demo.intro.esta'), t('demo.intro.estaExplica'))}
            {aparato(Monitor, t('demo.intro.incognito'), t('demo.intro.incognitoExplica', { direccion: location.origin }))}
            {aparato(Smartphone, t('demo.intro.celular'), t('demo.intro.celularExplica'))}
          </ol>
          <p className="caja caja-gris text-[15px]">{t('demo.intro.clave')}</p>
        </div>
        <figure className="flex flex-col items-center gap-2 border border-g300 p-4">
          <CodigoQr texto={descarga} tamano={176} etiqueta={t('demo.intro.qrDescarga')} />
          <figcaption className="apagado max-w-[200px] text-center">{t('demo.intro.qrDescargaTexto')}</figcaption>
        </figure>
      </div>
      <button className="btn btn-prim btn-grande self-start md:min-w-[320px]" onClick={alEmpezar}>{t('demo.intro.empezar')}</button>
    </div>
  )
}

function TarjetaPaso({ paso, n, estado, evidencia, carro, alListo, alSaltar }: {
  paso: PasoDemo; n: number; estado: 'hecho' | 'actual' | 'pendiente' | 'saltado'
  evidencia: Actividad | null; carro: CarroDemo | null; alListo: () => void; alSaltar: () => void
}) {
  const { t } = useTranslation()
  const valores = { tarjeta: carro?.tarjeta ?? 'T-…', cabina: carro?.cabina ?? '…' }
  const actual = estado === 'actual'
  return (
    <li className={`flex gap-3.5 border p-4 ${actual ? 'border-2 border-negro bg-blanco' : 'border-g300'} ${estado === 'pendiente' || estado === 'saltado' ? 'opacity-60' : ''}`}>
      <span className={`grid h-9 w-9 shrink-0 place-items-center text-[17px] font-extrabold ${estado === 'hecho' ? 'bg-verde text-blanco' : actual ? 'bg-amarillo' : 'bg-g100'}`}>
        {estado === 'hecho' ? <Check size={20} aria-label={t('demo.hecho')} /> : n}
      </span>
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        <div className="flex flex-wrap items-center gap-2">
          <b className="text-[17px] leading-snug">{t(`demo.pasos.${paso.id}.titulo`)}</b>
          {paso.opcional && <span className="chip text-g600">{t('demo.opcional')}</span>}
        </div>
        <div className="flex flex-wrap gap-1.5">
          {paso.aparatos.map((a, i) => {
            const Icono = ICONO_APARATO[a]
            return (
              <span key={a} className="inline-flex items-center gap-1.5 bg-g100 px-2 py-1 text-[13px] font-bold">
                <Icono size={15} aria-hidden /> {t(`demo.aparatos.${a}`)} · {t('demo.comoEntrar', { usuario: paso.usuarios[i] })}
              </span>
            )
          })}
        </div>
        {actual && (
          <>
            <p className="flex gap-2 text-[16px]"><Hand size={18} className="mt-0.5 shrink-0" aria-hidden /><span>{t(`demo.pasos.${paso.id}.haga`, valores)}</span></p>
            <p className="caja caja-gris flex gap-2 text-[15px]"><Eye size={18} className="mt-0.5 shrink-0" aria-hidden /><span><b>{t('demo.vera')}:</b> {t(`demo.pasos.${paso.id}.vera`, valores)}</span></p>
            <div className="flex flex-wrap items-center gap-2">
              {paso.manual
                ? <button className="btn btn-prim" onClick={alListo}><Check aria-hidden /> {t('demo.listo')}</button>
                : <span className="apagado flex items-center gap-2" role="status"><span className="h-2.5 w-2.5 animate-pulse bg-amarillo" aria-hidden /> {t('demo.esperando')}</span>}
              {paso.opcional && <button className="btn min-h-12 px-3 py-1.5 text-sm" onClick={alSaltar}>{t('demo.saltar')}</button>}
            </div>
          </>
        )}
        {estado === 'hecho' && evidencia && (
          <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[14px] text-g600">
            <span>{t('demo.hechoPor', { hora: horaExacta(evidencia.hora), nombre: evidencia.nombre })}</span>
            <ChipAparato aparato={evidencia.aparato} />
            {evidencia.diferido && evidencia.horaHecho && (
              <span className="text-ambar">{t('demo.sinRedHecho', { hecho: horaExacta(evidencia.horaHecho), llego: horaExacta(evidencia.hora) })}</span>
            )}
          </p>
        )}
      </div>
    </li>
  )
}

function PanelCarro({ carro, libre, terminado, verHoja }: { carro: CarroDemo | null; libre: string | null | undefined; terminado: boolean; verHoja: boolean }) {
  const { t } = useTranslation()
  if (!carro) {
    const enlace = libre ? `${location.origin}/t/${libre}` : null
    return (
      <section className="flex flex-col gap-2.5 border border-g300 p-4" aria-labelledby="titulo-carro">
        <h2 id="titulo-carro" className="text-[17px] font-extrabold">{t('demo.carro.titulo')}</h2>
        <p className="apagado">{t('demo.carro.sinCarro')}</p>
        {libre && enlace && (
          <div className="caja caja-gris flex flex-col gap-2">
            <span className="text-[15px]">{t('demo.carro.libre')}: <b>{libre}</b></span>
            <span className="text-[14px] text-g600">{t('demo.carro.abrirEnlace')}</span>
            <div className="flex items-center gap-2">
              <code className="min-w-0 flex-1 truncate border border-g300 bg-blanco px-2 py-1.5 text-[13px]">{enlace}</code>
              <Copiar texto={enlace} />
            </div>
          </div>
        )}
      </section>
    )
  }
  return (
    <section className="flex flex-col items-center gap-3 border-2 border-negro p-4 text-center" aria-labelledby="titulo-carro">
      <h2 id="titulo-carro" className="self-stretch text-left text-[17px] font-extrabold">{t('demo.carro.titulo')}</h2>
      <div className="self-stretch text-left">
        <div className="text-[30px] leading-none font-extrabold">{t('carro.cabina', { cabina: carro.cabina })}</div>
        <div className="apagado mt-1">{t('demo.carro.tarjeta', { tarjeta: carro.tarjeta })}</div>
      </div>
      <CodigoQr texto={`${direccionPublica()}/t/${carro.tarjeta}`} tamano={200} etiqueta={t('demo.carro.qr', { tarjeta: carro.tarjeta })} />
      <p className="apagado max-w-[240px]">{t('demo.carro.escanear')}</p>
      {terminado && verHoja && <Link className="btn btn-prim w-full" to={`/supervisor/carro/${carro.cabina}`}>{t('demo.verHoja')}</Link>}
    </section>
  )
}

// Lo que ya estaba al abrir no se resalta; lo que llega después se enciende unos segundos.
function useRecientes(eventos: Actividad[], listo: boolean) {
  const vistos = useRef<Set<string> | null>(null)
  const [recientes, setRecientes] = useState<ReadonlySet<string>>(new Set())
  useEffect(() => {
    if (!listo) return
    if (vistos.current === null) { vistos.current = new Set(eventos.map((e) => e.id)); return }
    const nuevos = eventos.map((e) => e.id).filter((id) => !vistos.current!.has(id))
    if (nuevos.length === 0) return
    nuevos.forEach((id) => vistos.current!.add(id))
    setRecientes((r) => new Set([...r, ...nuevos]))
    const reloj = setTimeout(() => setRecientes((r) => new Set([...r].filter((id) => !nuevos.includes(id)))), 2600)
    return () => clearTimeout(reloj)
  }, [eventos, listo])
  return recientes
}

function PanelActividad({ eventos, carro, listo }: { eventos: Actividad[]; carro: CarroDemo | null; listo: boolean }) {
  const { t } = useTranslation()
  const describir = useDescribir()
  const recientes = useRecientes(eventos, listo)
  return (
    <section className="flex flex-col border border-g300" aria-labelledby="titulo-actividad">
      <h2 id="titulo-actividad" className="flex items-center justify-between gap-2 border-b border-g300 px-4 py-3 text-[17px] font-extrabold">
        {t('demo.actividad.titulo')}
        <span className="flex items-center gap-1.5 text-[13px] font-bold text-g600"><span className="h-2 w-2 animate-pulse bg-verde" aria-hidden /> {t('demo.enVivo')}</span>
      </h2>
      {eventos.length === 0 && <p className="apagado p-4">{t('demo.actividad.vacia')}</p>}
      <ol className="flex max-h-[520px] flex-col overflow-y-auto" aria-live="polite">
        {eventos.map((e) => {
          const nuevo = recientes.has(e.id)
          const otro = !!carro && !!e.cabina && e.cabina !== carro.cabina
          return (
            <li key={e.id} className={`flex flex-col gap-1 border-b border-g100 px-4 py-2.5 ${otro ? 'opacity-50' : ''} ${nuevo ? 'animate-[recien-llegado_2.5s_ease-out]' : ''}`}>
              <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[13px] text-g600">
                <span className="font-mono">{horaExacta(e.hora)}</span>
                <ChipAparato aparato={e.aparato} />
                {e.cabina && <span>{t('carro.cabina', { cabina: e.cabina })}{otro ? ` · ${t('demo.actividad.otroCarro')}` : ''}</span>}
              </div>
              <div className="text-[15px]"><b>{e.nombre}</b> {describir(e)}{e.diferido && <span className="text-ambar"> · {t('demo.actividad.sinRed')}</span>}</div>
            </li>
          )
        })}
      </ol>
    </section>
  )
}

export function Demo({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const [inicio, setInicio] = useState<string | null>(() => leerLocal('demoInicio'))
  const [saltados, setSaltados] = useState<string[]>(leerSaltados)
  const [manuales, setManuales] = useState<string[]>(() => (leerLocal('demoManuales') ?? '').split(',').filter(Boolean))
  const actividad = useActividad(inicio)
  const esSupervisor = sesion.rol === 'Supervisor'
  // Una tarjeta libre del buzón para colgar en el paso 2 (la secuencia del día es de supervisión).
  const hoy = fechaPlanta()
  const secuencia = useQuery({
    queryKey: claves.secuencia(hoy),
    queryFn: async () => datos(await api.GET('/api/secuencia/turno', { params: { query: { fecha: hoy } } })),
    enabled: esSupervisor && !!inicio,
  })

  const eventos = useMemo(() => actividad.data ?? [], [actividad.data])
  const ascendente = useMemo(() => [...eventos].reverse(), [eventos])
  const asignacion = ascendente.find((a) => a.tipo === 'asignacion')
  const carro: CarroDemo | null = asignacion?.cabina
    ? { cabina: asignacion.cabina, tarjeta: String((asignacion.datos as Record<string, unknown> | null)?.tarjeta ?? '') }
    : null

  const evidencia = (p: PasoDemo) => (p.busca ? ascendente.find((a) => p.busca!(a, carro)) ?? null : null)
  const hecho = (p: PasoDemo) => (p.manual ? manuales.includes(p.id) : !!evidencia(p))
  const actualId = PASOS.find((p) => !hecho(p) && !saltados.includes(p.id))?.id
  const terminado = !actualId

  const empezar = () => {
    const ahora = new Date(Date.now() - 2000).toISOString()
    guardarLocal('demoInicio', ahora); guardarLocal('demoSaltados', '[]'); guardarLocal('demoManuales', '')
    setInicio(ahora); setSaltados([]); setManuales([])
  }
  const marcar = (id: string) => { const m = [...manuales, id]; setManuales(m); guardarLocal('demoManuales', m.join(',')) }
  const saltar = (id: string) => { const s = [...saltados, id]; setSaltados(s); guardarLocal('demoSaltados', JSON.stringify(s)) }

  return (
    <Marco sesion={sesion} titulo={t('demo.titulo')} conexion={conexion} ancho="tableta"
      extra={inicio ? <button className="btn min-h-12 px-3 py-1.5 text-sm" onClick={empezar}><RotateCcw size={16} aria-hidden /> {t('demo.reiniciar')}</button> : undefined}>
      {!inicio ? <Preparar alEmpezar={empezar} /> : (
        <div className="grid items-start gap-5 lg:grid-cols-[1.25fr_1fr]">
          <div className="flex flex-col gap-3">
            {terminado && <div className="caja caja-ok font-bold" role="status">{t('demo.terminado')}</div>}
            <ol className="flex flex-col gap-2.5">
              {PASOS.map((p, i) => (
                <TarjetaPaso key={p.id} paso={p} n={i + 1} carro={carro} evidencia={evidencia(p)}
                  estado={hecho(p) ? 'hecho' : p.id === actualId ? 'actual' : saltados.includes(p.id) ? 'saltado' : 'pendiente'}
                  alListo={() => marcar(p.id)} alSaltar={() => saltar(p.id)} />
              ))}
            </ol>
          </div>
          <div className="flex flex-col gap-3 lg:sticky lg:top-3">
            <PanelCarro carro={carro} libre={secuencia.data?.unaLibre} terminado={terminado} verHoja={esSupervisor} />
            <PanelActividad eventos={eventos} carro={carro} listo={actividad.isSuccess} />
          </div>
        </div>
      )}
    </Marco>
  )
}
