import { FileDown, Search, ShieldAlert, ShieldCheck } from 'lucide-react'
import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Route, Routes, useNavigate, useParams, useSearchParams } from 'react-router'
import { useBuscarGarantia, useGarantia, type Carro, type Garantia as DatosGarantia } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { nombreBase, nombreUbicacion } from '@/componentes/formato'
import { Cargando, Marco, MensajeError } from '@/componentes/Marco'
import i18n from '@/i18n'
import { fecha, tc } from '@/i18n/textos'
import type { Sesion } from '@/sesion/sesion'
import { HojaVirtual } from './garantia/HojaVirtual'

const momento = (v: string) => fecha(v, { weekday: 'short', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hourCycle: 'h23' })
const dia = (v: string) => fecha(v, { day: 'numeric', month: 'long', year: 'numeric' })

// Garantía y posventa: hoy busca hoja por hoja en el archivo. Aquí, por VIN, cabina u orden, en un segundo.
export function Garantia({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  return (
    <Routes>
      {/* La hoja sola, para imprimir o guardar como PDF: sin la cabecera de la app. */}
      <Route path="hoja/:cabina" element={<HojaParaImprimir />} />
      <Route path="*" element={
        <Marco sesion={sesion} titulo={t('roles.Garantia')} conexion={conexion} ancho="tableta">
          <Routes>
            <Route index element={<Buscar />} />
            <Route path="carro/:cabina" element={<Detalle />} />
          </Routes>
        </Marco>
      } />
    </Routes>
  )
}

function Buscador({ inicial = '' }: { inicial?: string }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const [q, setQ] = useState(inicial)
  const enviar = (e: FormEvent) => { e.preventDefault(); ir(`/garantia?q=${encodeURIComponent(q.trim())}`) }
  return (
    <form onSubmit={enviar} className="flex gap-2">
      <label htmlFor="buscar" className="sr-only">{t('garantia.etiquetaBuscar')}</label>
      <input id="buscar" className="campo" value={q} onChange={(e) => setQ(e.target.value)} placeholder={t('garantia.placeholder')} autoComplete="off" spellCheck={false} />
      <button className="btn btn-prim shrink-0" disabled={q.trim().length < 3}><Search aria-hidden /> {t('garantia.buscar')}</button>
    </form>
  )
}

function Buscar() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const [buscar] = useSearchParams()
  const q = buscar.get('q') ?? ''
  const r = useBuscarGarantia(q)
  return (
    <>
      <h1 className="titulo">{t('garantia.titulo')}</h1>
      <Buscador inicial={q} />
      {q.length >= 3 && r.isPending && <Cargando />}
      <MensajeError error={r.error} />
      {r.data?.length === 0 && <div className="caja caja-gris">{t('garantia.sinResultados', { q })}</div>}
      <div className="flex flex-col border-t border-g300">
        {r.data?.map((c) => (
          <button key={c.cabina} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100" onClick={() => ir(`/garantia/carro/${c.cabina}`)}>
            <div className="min-w-0 flex-1">
              <b className="block text-[15px]">VIN {c.vin} · {t('carro.cabina', { cabina: c.cabina })}</b>
              <span className="text-[13px] text-g600">{tc(c.modelo)} · {tc(c.color)} · {t('garantia.orden', { orden: c.ordenFabricacion })}</span>
            </div>
            <span className="text-[13px] text-g600">{c.certificado ? t('garantia.certificadoEl', { fecha: dia(c.certificado) }) : t('garantia.enLinea')}</span>
          </button>
        ))}
      </div>
    </>
  )
}

// La hoja del carro con su historia. El supervisor la abre desde el QR, sin el buscador de garantía.
export function Detalle({ buscador = true }: { buscador?: boolean }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const g = useGarantia(cabina)
  if (g.isPending) return <Cargando />
  if (!g.data) return <MensajeError error={g.error} />
  const c = g.data.carro
  const i = g.data.integridad

  return (
    <>
      {buscador && <Buscador />}
      <div className="grid gap-2 border border-negro p-3.5 sm:grid-cols-3">
        <Campo titulo="VIN">{c.vin}</Campo>
        <Campo titulo={t('garantia.cabina')}>{c.cabina}</Campo>
        <Campo titulo={t('garantia.ordenFabricacion')}>{c.ordenFabricacion}</Campo>
        <Campo titulo={t('garantia.modelo')}>{tc(c.modelo)} · {tc(c.color)}</Campo>
        <Campo titulo={t('recuadros.Motor')}>{c.motor ?? '—'}</Campo>
        <Campo titulo={t('garantia.estado')}>
          {c.certificacion ? t('garantia.certificadoEl', { fecha: dia(c.certificacion.hora) }) : `${t('garantia.enLinea')} · ${nombreUbicacion(c.ubicacion)}`}
        </Campo>
      </div>

      {i.estado === 'integro' && (
        <div className="caja caja-ok flex items-start gap-3">
          <ShieldCheck className="mt-0.5 shrink-0 text-verde" aria-hidden />
          <div><Trans t={t} i18nKey="garantia.integro" values={{ fecha: dia(i.certificadoEn!), huella: `${i.huella!.slice(0, 16)}…` }}
            components={{ b: <b />, m: <span className="font-mono" /> }} /></div>
        </div>
      )}
      {i.estado === 'alterado' && (
        <div className="caja caja-alerta flex items-start gap-3" role="alert">
          <ShieldAlert className="mt-0.5 shrink-0 text-rojo" aria-hidden />
          <div><Trans t={t} i18nKey="garantia.alterado" values={{ fecha: dia(i.certificadoEn!) }} components={{ b: <b /> }} /></div>
        </div>
      )}
      {i.estado === 'sin-certificar' && <div className="caja caja-aviso">{t('garantia.sinCertificar')}</div>}

      <div className="grid items-start gap-5 lg:grid-cols-[1fr_1.15fr]">
        <section>
          <h2 className="mb-2 text-[17px] font-extrabold">{t('garantia.historia')}</h2>
          <LineaDeTiempo carro={c} />
        </section>
        <section className="flex flex-col gap-3">
          <div className="flex items-center justify-between gap-3">
            <h2 className="text-[17px] font-extrabold">{t('garantia.etiquetaVirtual')}</h2>
            <a className="btn btn-prim min-h-11" href={`/garantia/hoja/${c.cabina}`} target="_blank" rel="noopener"><FileDown aria-hidden /> {t('garantia.descargarPdf')}</a>
          </div>
          <HojaVirtual garantia={g.data} />
        </section>
      </div>
    </>
  )
}

function Campo({ titulo, children }: { titulo: string; children: ReactNode }) {
  return <div><div className="text-xs text-g600">{titulo}</div><div className="font-bold break-all">{children}</div></div>
}

interface Evento { hora: string; base: string; texto: string }

// La historia del carro en lenguaje de planta, ordenada en el tiempo. Cada defecto en una sola línea:
// quién lo encontró, quién lo recuperó (sello redondo) y quién lo validó (sello cuadrado).
function eventos(c: Carro): Evento[] {
  const t = i18n.t
  const lista: Evento[] = []
  const vb = (r: string) => c.voBos.find((v) => v.recuadro === r)
  const sanop = vb('Sanop')
  if (sanop?.hora) lista.push({ hora: sanop.hora, base: t('ubicaciones.BaseRodante'), texto: t('garantia.ev.alta', { datos: tc(sanop.datos) }) })

  for (const d of c.defectos) {
    const h = d.historial
    const registro = h.find((m) => m.accion === 'Registrado')
    const recupero = [...h].reverse().find((m) => m.accion === 'Recuperado')
    const valido = [...h].reverse().find((m) => m.accion === 'Validado')
    const rechazos = h.filter((m) => m.accion === 'Rechazado').length
    const donde = d.sistema ? tc(d.sistema) : `${d.pieza ?? ''} ${d.celda ?? ''}`.trim()
    let texto = t('garantia.ev.defecto', { problema: tc(d.problema), donde })
    if (d.puestoOrigen) texto += ` ${t('garantia.ev.nace', { puesto: tc(d.puestoOrigen) })}`
    if (d.descripcion) texto += ` («${d.descripcion}»)`
    texto += ` · ${t('garantia.ev.encontrado', { nombre: registro?.nombre ?? d.registradoPor })}`
    if (recupero) texto += ` · ${t('garantia.ev.recuperado', { nombre: recupero.nombre, sello: recupero.sello })}`
    if (rechazos) texto += ` · ${t('garantia.ev.rechazos', { count: rechazos })}`
    if (valido) texto += ` ${t('garantia.ev.validado', { nombre: valido.nombre, sello: valido.sello })}`
    if (d.estado === 'Anulado') texto += ` · ${t('garantia.ev.anulado', { motivo: tc([...h].reverse().find((m) => m.detalle)?.detalle) })}`
    if (d.estado === 'Pendiente' || d.estado === 'Reportado') texto += ` · ${t('estados.Pendiente')}`
    lista.push({ hora: d.creadoEn, base: nombreBase(d.base), texto })
  }

  for (const r of ['Soldadura', 'Pintura', 'Ensamble', 'Madc']) {
    const v = vb(r)
    if (v?.hora) lista.push({ hora: v.hora, base: nombreBase(r), texto: t('garantia.ev.vobo', { base: nombreBase(r), usuario: v.usuario }) })
  }
  const motor = vb('Motor'), llaves = vb('Llaves')
  if (motor?.hora) {
    let texto = `${t('recuadros.Motor')} ${motor.datos ?? ''}`
    if (llaves?.datos) texto += ` · ${t('garantia.ev.llaves', { llaves: llaves.datos.replace(';', ' / ') })}`
    lista.push({ hora: motor.hora, base: nombreBase('Ensamble'), texto })
  }
  const controles = c.voBos.filter((v) => ['Pev', 'Alineacion', 'Rodaje', 'Pista', 'Guaje', 'Pesd', 'Vigilancia'].includes(v.recuadro) && v.hora)
  for (const v of controles.filter((x) => x.resultado === 'Nok')) {
    lista.push({ hora: v.hora!, base: nombreBase('ControlesFinales'), texto: t('garantia.ev.nok', { recuadro: t(`recuadros.${v.recuadro}`), detalle: tc(v.detalle) }) })
  }
  if (controles.length) {
    const ultimo = controles.reduce((a, b) => (a.hora! > b.hora! ? a : b))
    const ok = controles.filter((x) => x.resultado === 'Ok').length
    lista.push({ hora: ultimo.hora!, base: nombreBase('ControlesFinales'), texto: t('garantia.ev.controles', { ok, total: controles.length }) })
  }
  for (const f of c.ficha) {
    let texto = t('garantia.ev.ficha', { sistema: tc(f.sistema), sello: f.sello })
    if (f.piezasIntervenidas.length) texto += ` · ${t('garantia.ev.piezas', { piezas: f.piezasIntervenidas.map(tc).join(', ') })}`
    lista.push({ hora: f.hora, base: 'MADC', texto })
  }
  if (c.certificacion) lista.push({ hora: c.certificacion.hora, base: 'MADC', texto: t('garantia.ev.certificado', { nombre: c.certificacion.nombre, rol: t('roles.PagadorFinal') }) })

  return lista.sort((a, b) => a.hora.localeCompare(b.hora))
}

function LineaDeTiempo({ carro }: { carro: Carro }) {
  return (
    <ol className="flex flex-col border-t border-g300">
      {eventos(carro).map((e, i) => (
        <li key={i} className="grid grid-cols-[120px_1fr] gap-3 border-b border-g300 py-2.5 text-sm">
          <span className="text-g600">{momento(e.hora)}</span>
          <span><b>{e.base}</b> · {e.texto}</span>
        </li>
      ))}
    </ol>
  )
}

// La hoja sola en A4. Al cargar abre el diálogo de impresión: «Guardar como PDF» deja el archivo.
// Con ?vista=1 solo se muestra, sin abrir el diálogo.
function HojaParaImprimir() {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const g = useGarantia(cabina)
  const [buscar] = useSearchParams()
  const soloVer = buscar.get('vista') === '1'
  useEffect(() => {
    if (!g.data || soloVer) return
    document.title = t('garantia.tituloPdf', { vin: g.data.carro.vin })
    const temporizador = window.setTimeout(() => window.print(), 400)
    return () => window.clearTimeout(temporizador)
  }, [g.data, soloVer, t])
  if (!g.data) return g.error ? <MensajeError error={g.error} /> : <Cargando />
  return (
    <div className="mx-auto max-w-[800px] bg-blanco p-4 print:max-w-none print:p-0">
      <p className="no-imprimir mb-3 text-sm text-g600">{t('garantia.sinDialogo')}</p>
      <HojaVirtual garantia={g.data as DatosGarantia} />
    </div>
  )
}
