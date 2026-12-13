import { useState, type ReactNode } from 'react'
import { CircleAlert, CircleCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { formato } from './numeros'
import { useAncho } from './useAncho'

// Piezas del tablero. Marcas finas: barras de 18 px con el extremo de dato redondeado y la base recta,
// rejilla de línea fina, el valor escrito junto a cada barra y «lo normal» como una raya negra con borde blanco.
// Datos en gris; lo que importa va en negro. Rojo y verde solo para estados, con icono y texto.

const TONOS = {
  normal: 'border-t-borde bg-t-tarjeta',
  destacada: 'border-negro bg-t-tarjeta',
  aviso: 'border-ambar bg-t-tarjeta',
  alerta: 'border-t-rojo bg-t-tarjeta',
}

export function Tarjeta({ titulo, sub, extra, children, destacada, tono, className = '' }: {
  titulo?: ReactNode; sub?: ReactNode; extra?: ReactNode; children: ReactNode; destacada?: boolean; tono?: 'aviso' | 'alerta'; className?: string
}) {
  return (
    <section className={`flex flex-col gap-3 border p-4 ${TONOS[tono ?? (destacada ? 'destacada' : 'normal')]} ${className}`}>
      {(titulo || sub || extra) && (
        <header className="flex items-start gap-3">
          <div className="min-w-0 flex-1">
            {titulo && <h2 className="text-[17px] leading-tight font-extrabold text-t-texto">{titulo}</h2>}
            {sub && <p className="mt-0.5 text-[13px] text-t-texto2">{sub}</p>}
          </div>
          {extra}
        </header>
      )}
      {children}
    </section>
  )
}

// Una cifra con su etiqueta. La principal de cada vista va sobre amarillo, para saber dónde mirar primero.
export function Cifra({ valor, etiqueta, contexto, principal }: { valor: ReactNode; etiqueta: string; contexto?: ReactNode; principal?: boolean }) {
  return (
    <div className={`flex flex-col border p-4 ${principal ? 'border-amarillo bg-amarillo text-negro' : 'border-t-borde bg-t-tarjeta text-t-texto'}`}>
      <div className={`leading-none font-extrabold tabular-nums ${principal ? 'text-[52px]' : 'text-[40px]'}`}>{valor}</div>
      <div className={`mt-2 text-[13px] leading-snug ${principal ? 'font-semibold' : 'text-t-texto2'}`}>{etiqueta}</div>
      {contexto && <div className={`mt-auto pt-1.5 text-[13px] ${principal ? '' : 'text-t-texto'}`}>{contexto}</div>}
    </div>
  )
}

// Número pequeño junto al título de una tarjeta: cuántos hay en la lista.
export function Cuenta({ n, alerta }: { n: number; alerta?: boolean }) {
  return <span className={`grid h-7 min-w-7 place-items-center px-1.5 text-sm font-extrabold tabular-nums ${alerta && n > 0 ? 'bg-t-rojo text-blanco' : 'bg-t-pista text-t-texto'}`}>{n}</span>
}

export interface FilaBarra { clave: string; etiqueta: string; sub?: string; valor: number; normal?: number | null; destacada?: boolean; alerta?: boolean }

// Barras horizontales: una categoría por fila, el valor al final y lo normal como raya. En una tarjeta angosta
// (el celular) el nombre va arriba de la barra para no cortarlo.
export function BarrasH({ filas, unidad = '', alElegir, seleccionada, conNormal }: {
  filas: FilaBarra[]; unidad?: string; alElegir?: (clave: string) => void; seleccionada?: string | null; conNormal?: boolean
}) {
  const { t } = useTranslation()
  const tope = Math.max(1, ...filas.map((f) => Math.max(f.valor, f.normal ?? 0)))
  return (
    <div className="@container flex flex-col gap-1.5" role="list">
      {conNormal && <LeyendaNormal />}
      {filas.map((f) => {
        const sel = seleccionada === f.clave
        const contenido = (
          <>
            <span className="col-span-2 min-w-0 text-sm leading-tight text-t-texto @sm:col-span-1">
              <span className="block truncate">{f.etiqueta}</span>
              {f.sub && <small className="block truncate text-sm text-t-texto2">{f.sub}</small>}
            </span>
            <span className="relative block h-[18px] bg-t-pista">
              <span className={`block h-full rounded-r-[4px] ${f.destacada || sel ? 'bg-t-texto' : 'bg-t-barra'}`} style={{ width: `${(100 * f.valor) / tope}%` }} />
              {f.normal != null && (
                <span className="absolute -top-1 -bottom-1 w-0.5 bg-t-texto shadow-[0_0_0_2px_var(--color-blanco)]" style={{ left: `calc(${(100 * f.normal) / tope}% - 1px)` }} title={t('tablero.loNormalValor', { valor: `${formato(f.normal)}${unidad}` })} />
              )}
            </span>
            <span className="flex items-center justify-end gap-1 text-right text-sm font-extrabold whitespace-nowrap text-t-texto tabular-nums">
              {f.alerta && <CircleAlert size={15} className="text-t-rojo" aria-label={t('tablero.masDeLoNormal')} />}
              {formato(f.valor)}{unidad}
            </span>
          </>
        )
        const clase = `grid w-full grid-cols-[minmax(0,1fr)_64px] items-center gap-x-2.5 gap-y-1 border-l-[3px] py-1 pl-1.5 text-left @sm:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)_64px] ${sel ? 'border-negro bg-g50' : 'border-transparent'}`
        return alElegir
          ? <button key={f.clave} role="listitem" className={`${clase} hover:bg-g50`} aria-pressed={sel} onClick={() => alElegir(f.clave)}>{contenido}</button>
          : <div key={f.clave} role="listitem" className={clase}>{contenido}</div>
      })}
    </div>
  )
}

function LeyendaNormal() {
  const { t } = useTranslation()
  return (
    <div className="flex items-center gap-4 text-sm text-t-texto2">
      <span className="flex items-center gap-1.5"><span className="inline-block h-2.5 w-4 rounded-r-[3px] bg-t-barra" />{t('tablero.hoy')}</span>
      <span className="flex items-center gap-1.5"><span className="inline-block h-3.5 w-0.5 bg-t-texto" />{t('tablero.loNormalHora')}</span>
    </div>
  )
}

export interface Hora { hora: string; real?: number | null; normal: number; proyectado?: number | null }

// Carros por hora: columnas reales en gris, las horas que faltan con borde punteado (proyección al ritmo
// actual) y lo normal como raya. Cada columna muestra su detalle al pasar el puntero o con el teclado.
export function ColumnasPorHora({ horas }: { horas: Hora[] }) {
  const { t } = useTranslation()
  const [fijada, setFijada] = useState<number | null>(null)
  const [sobre, setSobre] = useState<number | null>(null)
  const activa = fijada ?? sobre
  const [tabla, setTabla] = useState(false)
  const [medir, ancho] = useAncho()
  const alto = 200, abajo = 24, arriba = 12
  const tope = Math.max(5, ...horas.map((h) => Math.max(h.real ?? 0, h.proyectado ?? 0, h.normal))) * 1.1
  const paso = ancho / horas.length
  const barra = Math.min(28, paso * 0.55)
  const y = (v: number) => arriba + (alto - arriba) * (1 - v / tope)
  const marcas = [0, 5, 10, 15, 20].filter((m) => m <= tope)

  if (tabla) {
    return (
      <div ref={medir}>
        <table className="w-full text-sm text-t-texto tabular-nums">
          <thead><tr className="text-left text-sm text-t-texto2"><th className="py-1">{t('tablero.hora')}</th><th>{t('tablero.salieron')}</th><th>{t('tablero.loNormal')}</th><th>{t('tablero.proyeccion')}</th></tr></thead>
          <tbody>{horas.map((h) => (
            <tr key={h.hora} className="border-t border-t-borde"><td className="py-1">{h.hora}</td><td>{h.real ?? '—'}</td><td>{formato(h.normal)}</td><td>{h.proyectado != null ? formato(h.proyectado) : '—'}</td></tr>
          ))}</tbody>
        </table>
        <button className="btn mt-3 min-h-12 px-3 py-2 text-sm" onClick={() => setTabla(false)}>{t('tablero.verGrafica')}</button>
      </div>
    )
  }

  const h = activa != null ? horas[activa] : null
  return (
    <div className="relative" ref={medir}>
      <div className="mb-2 flex flex-wrap items-center gap-4 text-sm text-t-texto2">
        <span className="flex items-center gap-1.5"><span className="inline-block h-3 w-3 rounded-t-[3px] bg-t-barra" />{t('tablero.salieron')}</span>
        <span className="flex items-center gap-1.5"><span className="inline-block h-3 w-3 rounded-t-[3px] border border-dashed border-t-texto2" />{t('tablero.proyeccionRitmo')}</span>
        <span className="flex items-center gap-1.5"><span className="inline-block h-0.5 w-3.5 bg-t-texto" />{t('tablero.loNormal')}</span>
      </div>
      <svg viewBox={`0 0 ${ancho} ${alto + abajo}`} className="block h-auto w-full" role="img" aria-label={t('tablero.porHoraAria')}>
        {marcas.map((m) => (
          <g key={m}>
            <line x1={0} x2={ancho} y1={y(m)} y2={y(m)} stroke="var(--color-t-borde)" strokeWidth={1} />
            <text x={2} y={y(m) - 3} fontSize={14} fill="var(--color-t-texto2)">{m}</text>
          </g>
        ))}
        {horas.map((hh, i) => {
          const x = i * paso + (paso - barra) / 2
          const real = hh.real ?? 0
          const total = hh.proyectado ?? real
          const radio = 4
          return (
            <g key={hh.hora} tabIndex={0} role="button" onClick={() => setFijada((actual) => actual === i ? null : i)} onPointerEnter={() => setSobre(i)} onPointerLeave={() => setSobre(null)} onFocus={() => setSobre(i)} onBlur={() => setSobre(null)}
              aria-label={`${hh.hora}: ${t('tablero.carros', { count: hh.real ?? 0 })}, ${t('tablero.loNormal')} ${formato(hh.normal)}${hh.proyectado != null ? `, ${t('tablero.proyeccion')} ${formato(hh.proyectado)}` : ''}`}>
              <rect x={i * paso} y={0} width={paso} height={alto + abajo} fill="transparent" />
              {hh.proyectado != null && total > real && (
                <path d={columna(x, y(total), barra, y(real) - y(total), radio)} fill="none" stroke="var(--color-t-texto2)" strokeWidth={1.5} strokeDasharray="4 3" />
              )}
              {real > 0 && <><path d={columna(x, y(real), barra, alto - y(real), hh.proyectado != null && total > real ? 0 : radio)} fill={activa === i ? 'var(--color-t-texto2)' : 'var(--color-t-barra)'} /><text x={x + barra / 2} y={Math.max(14, y(real) - 5)} fontSize={14} fontWeight="700" textAnchor="middle" fill="var(--color-t-texto)">{real}</text></>}
              <line x1={x - 4} x2={x + barra + 4} y1={y(hh.normal)} y2={y(hh.normal)} stroke="var(--color-blanco)" strokeWidth={5} />
              <line x1={x - 3} x2={x + barra + 3} y1={y(hh.normal)} y2={y(hh.normal)} stroke="var(--color-t-texto)" strokeWidth={2} />
              {/* En el celular las horas no caben todas: una sí y otra no, para que no se monten. */}
              {(paso >= 48 || i % 2 === 0) && <text x={x + barra / 2} y={alto + 17} fontSize={14} textAnchor="middle" fill="var(--color-t-texto2)">{hh.hora}</text>}
            </g>
          )
        })}
        <line x1={0} x2={ancho} y1={alto} y2={alto} stroke="var(--color-t-borde)" strokeWidth={1} />
      </svg>
      {h && activa != null && (
        <div className="pointer-events-none absolute top-6 z-10 min-w-36 border border-g300 bg-blanco px-3 py-2 text-sm text-t-texto2 shadow-lg"
          style={{ left: `min(calc(${((activa + 0.5) / horas.length) * 100}% + 8px), calc(100% - 9rem))` }}>
          <div className="mb-1 text-t-texto">{h.hora}</div>
          <div><b className="text-base text-t-texto">{h.real ?? 0}</b> {t('tablero.salieron')}</div>
          <div><b className="text-t-texto">{formato(h.normal)}</b> {t('tablero.loNormal')}</div>
          {h.proyectado != null && <div><b className="text-t-texto">{formato(h.proyectado)}</b> {t('tablero.proyeccion')}</div>}
        </div>
      )}
      <button className="btn mt-3 min-h-12 px-3 py-2 text-sm" onClick={() => setTabla(true)}>{t('tablero.verTabla')}</button>
    </div>
  )
}

// Columna con el extremo de dato redondeado y la base recta.
function columna(x: number, y: number, ancho: number, alto: number, radio: number) {
  const r = Math.min(radio, alto, ancho / 2)
  return `M${x},${y + alto} V${y + r} Q${x},${y} ${x + r},${y} H${x + ancho - r} Q${x + ancho},${y} ${x + ancho},${y + r} V${y + alto} Z`
}

// Cambio frente a otro periodo: icono y palabra, nunca solo color. Sin flechas: «peor» puede ser un número
// que sube (defectos) o que baja (carros), y una flecha contraria al número confunde.
export function Cambio({ mejor }: { mejor: boolean | null | undefined }) {
  const { t } = useTranslation()
  if (mejor == null) return <span className="text-xs font-bold text-t-texto2">{t('tablero.igual')}</span>
  return mejor
    ? <span className="inline-flex items-center gap-1 border border-t-verde bg-t-tarjeta px-2 py-0.5 text-xs font-extrabold text-t-verde"><CircleCheck size={14} aria-hidden />{t('tablero.mejor')}</span>
    : <span className="inline-flex items-center gap-1 border border-t-rojo bg-t-tarjeta px-2 py-0.5 text-xs font-extrabold text-t-rojo"><CircleAlert size={14} aria-hidden />{t('tablero.peor')}</span>
}

