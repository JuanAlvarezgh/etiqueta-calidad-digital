import { useState } from 'react'
import { CircleAlert, Repeat } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useTrazabilidad, type Trazabilidad as Datos, type VistaTurno } from '@/api/consultas'
import { PIEZAS } from '@/catalogo'
import { nombreBase } from '@/componentes/formato'
import { fecha, tc, textoDe } from '@/i18n/textos'
import { url } from '@/nativo/plataforma'
import { BarrasH, Tarjeta } from './Graficos'
import { formato } from './numeros'

type TipoAlerta = Datos['alertasRecientes'][number]['tipo']
const TONO_ALERTA: Record<TipoAlerta, string> = {
  MasDeLoNormal: 'border-t-rojo bg-t-tarjeta text-t-rojo',
  Repeticion: 'border-ambar bg-t-tarjeta text-ambar',
  CierreEnLote: 'border-t-texto text-t-texto',
  FalsaAlarmaEvitada: 'border-g300 text-t-texto2',
}

// 2 · Trazabilidad: qué se repite, dónde nace, dónde espera el carro. Nunca por persona.
export function Trazabilidad({ turno }: { turno: VistaTurno }) {
  const { t } = useTranslation()
  const traza = useTrazabilidad(turno)
  const [elegido, setElegido] = useState<string | null>(null)
  const [baseCalor, setBaseCalor] = useState<'Soldadura' | 'Pintura'>('Soldadura')
  const [paretoCompleto, setParetoCompleto] = useState(false)
  const [historialAbierto, setHistorialAbierto] = useState(false)
  if (!traza.data) return <div className="text-t-texto2">{t('comun.cargando')}</div>

  const d = traza.data
  const clave = (p: Datos['pareto'][number]) => `${p.base}|${p.problema}`
  const sel = d.pareto.find((p) => clave(p) === elegido) ?? d.pareto[0]
  const esperaMayor = [...d.esperas].filter((e) => e.minutos != null).sort((a, b) => (b.minutos ?? 0) - (a.minutos ?? 0))[0]
  const alertas = d.alertasRecientes

  return (
    <div className={`flex flex-col gap-4 transition-opacity ${traza.isPlaceholderData || traza.isFetching ? 'opacity-80' : ''}`}>
      {(d.repeticiones.length > 0 || d.pareto.some((p) => p.masDeLoNormal)) && <section className="grid gap-3 md:grid-cols-3">
        {d.repeticiones.slice(0, 3).map((r) => <Tarjeta key={`${r.problema}-${r.donde}-${r.hora}`} tono="aviso" titulo={<span className="flex items-center gap-2"><Repeat size={18} aria-hidden />{t('tablero.alertaRepeticion')}</span>}><p className="text-sm">{t('tablero.repeticion', { problema: tc(r.problema), donde: tc(r.donde), base: nombreBase(r.base), motivo: t(`servidor.motivoRepeticion.${r.motivo}`), cabinas: r.cabinas.join(', ') })}</p></Tarjeta>)}
        {d.repeticiones.length < 3 && d.pareto.filter((p) => p.masDeLoNormal).slice(0, 3 - d.repeticiones.length).map((p) => <Tarjeta key={clave(p)} tono="alerta" titulo={<span className="flex items-center gap-2"><CircleAlert size={18} aria-hidden />{tc(p.problema)}</span>}><p className="text-sm"><b className="bg-amarillo px-1 text-negro">{t('tablero.paraDecidir')}</b> {textoDe(p.paraDecidir)}</p></Tarjeta>)}
      </section>}
      <div className="grid items-start gap-4 lg:grid-cols-[1.1fr_1fr]">
        <div className="flex flex-col gap-4">
          <Tarjeta titulo={t('tablero.masComunes')} sub={`${textoDe(d.resumen)} ${t('tablero.toqueUno')}`}>
            {d.pareto.length === 0 ? <p className="text-sm text-t-texto2">{t('servidor.tablero.sinDefectos')}</p> : (
              <BarrasH conNormal seleccionada={sel ? clave(sel) : null} alElegir={setElegido}
                filas={(paretoCompleto ? d.pareto : d.pareto.slice(0, 5)).map((p) => ({ clave: clave(p), etiqueta: tc(p.problema), sub: nombreBase(p.base), valor: p.hoy, normal: p.normal, alerta: p.masDeLoNormal }))} />
            )}
            {d.pareto.length > 5 && <button className="btn mt-1 min-h-12 self-start px-3 py-2 text-sm" onClick={() => setParetoCompleto((completo) => !completo)}>{paretoCompleto ? t('supervisor.problemas.verMenos') : t('supervisor.problemas.verTodos', { count: d.pareto.length })}</button>}
          </Tarjeta>
          {sel && (
            <Tarjeta destacada titulo={tc(sel.problema)} sub={t('tablero.hoyVan', { base: nombreBase(sel.base), hoy: sel.hoy, normal: formato(sel.normal) })}>
              {sel.masDeLoNormal && <p className="flex items-center gap-1.5 text-sm font-extrabold text-t-rojo"><CircleAlert size={16} aria-hidden />{t('tablero.masDeLoNormal')}</p>}
              <div className="grid gap-4 sm:grid-cols-2">
                <div><h3 className="mb-1.5 text-sm font-bold text-t-texto2">{t('tablero.dondeNace')}</h3><BarrasH filas={sel.porPuesto.map((x) => ({ clave: x.nombre, etiqueta: tc(x.nombre), valor: x.cantidad }))} /></div>
                <div><h3 className="mb-1.5 text-sm font-bold text-t-texto2">{t('tablero.enQueModelo')}</h3><BarrasH filas={sel.porModelo.map((x) => ({ clave: x.nombre, etiqueta: tc(x.nombre), valor: x.cantidad }))} /></div>
              </div>
              <p className="text-[15px]"><b className="bg-amarillo px-1 text-negro">{t('tablero.paraDecidir')}</b> {textoDe(sel.paraDecidir)}</p>
            </Tarjeta>
          )}
        </div>

        <div className="flex flex-col gap-4">
          <Tarjeta titulo={t('tablero.dondeEspera')} sub={t('tablero.dondeEsperaSub')}>
            <BarrasH conNormal unidad=" min" filas={d.esperas.map((e) => ({ clave: e.etapa, etiqueta: t(`tablero.etapas.${e.etapa}`), valor: e.minutos ?? 0, normal: e.normal, destacada: e.etapa === esperaMayor?.etapa }))} />
            {esperaMayor && <p className="text-sm"><b className="bg-amarillo px-1 text-negro">{t('tablero.paraDecidir')}</b> {t('tablero.mayorEspera', { etapa: t(`tablero.etapas.${esperaMayor.etapa}`) })}</p>}
          </Tarjeta>
          <Tarjeta titulo={t('tablero.calor', { base: nombreBase(baseCalor) })}>
            <div className="flex gap-1.5">
              {(['Soldadura', 'Pintura'] as const).map((b) => (
                <button key={b} className="filtro" onClick={() => setBaseCalor(b)} aria-pressed={baseCalor === b}>{nombreBase(b)}</button>
              ))}
            </div>
            <MapaCalor puntos={d.calor.filter((c) => c.base === baseCalor).map((c) => [c.pieza, c.cantidad])} />
          </Tarjeta>
        </div>
      </div>

      <Tarjeta titulo={t('supervisor.problemas.historial')} sub={t('tablero.alertasSub')}>
        <button className="btn min-h-12 self-start px-3 py-2 text-sm" aria-expanded={historialAbierto} onClick={() => setHistorialAbierto((abierto) => !abierto)}>{historialAbierto ? t('supervisor.problemas.ocultarHistorial') : t('supervisor.problemas.verHistorial')}</button>
        {historialAbierto && <div className="flex flex-col">
          {alertas.length === 0 && <p className="text-sm text-t-texto2">{t('tablero.sinAlertas')}</p>}
          {alertas.map((a, i) => (
            <div key={i} className="grid grid-cols-[120px_160px_1fr] items-start gap-3 border-t border-t-borde py-2.5 text-sm max-sm:grid-cols-1 max-sm:gap-1">
              <span className="text-t-texto2">{fecha(`${a.dia}T12:00:00`, { weekday: 'short', day: 'numeric', month: 'short' })} · {t(`turnos.${a.turno}`)}</span>
              <span><span className={`inline-block border px-2 py-0.5 text-xs font-extrabold ${TONO_ALERTA[a.tipo]}`}>{t(`tablero.tiposAlerta.${a.tipo}`)}</span></span>
              <span>{textoDe(a.mensaje)}{a.paraDecidir ? ` ${textoDe(a.paraDecidir)}` : ''}</span>
            </div>
          ))}
        </div>}
      </Tarjeta>
    </div>
  )
}

// Mapa de calor sobre el dibujo de la hoja: un círculo por pieza, más grande donde hay más defectos.
function MapaCalor({ puntos }: { puntos: [string, number][] }) {
  const { t } = useTranslation()
  const tope = Math.max(1, ...puntos.map(([, n]) => n))
  return (
    <div className="relative mx-auto aspect-[500/824] w-full max-w-[260px] bg-blanco">
      <img src={url('/api/recursos/dibujo-piezas')} alt={t('mapa.dibujo')} className="block h-full w-full opacity-80" />
      {puntos.map(([codigo, n]) => {
        const p = PIEZAS.find((x) => x.codigo === codigo)
        if (!p) return null
        const tam = 22 + 34 * Math.sqrt(n / tope)
        return (
          <span key={codigo} title={`${codigo}: ${n}`} className="absolute grid -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full bg-rojo/45 text-[13px] font-extrabold text-blanco ring-2 ring-rojo"
            style={{ left: `${p.x + p.w / 2}%`, top: `${p.y + p.h / 2}%`, width: tam, height: tam }}>{n}</span>
        )
      })}
      {puntos.length === 0 && <span className="absolute inset-x-0 top-1/2 text-center text-sm text-g600">{t('tablero.calorVacio')}</span>}
    </div>
  )
}
