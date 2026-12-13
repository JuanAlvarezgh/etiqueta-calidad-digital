import { CircleAlert } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useConteos, usePrediccion, type Conteos, type Prediccion as Datos, type VistaTurno } from '@/api/consultas'
import { nombreBase } from '@/componentes/formato'
import i18n from '@/i18n'
import { fecha, numero, tc, textoDe } from '@/i18n/textos'
import { fechaPlanta, horaPlanta } from '@/util/hora'
import { Cambio, Cifra, Tarjeta } from './Graficos'
import { LotesDelDiaTablero } from './Lotes'
import { formato } from './numeros'
import { useAncho } from './useAncho'

const CONTRA = ['ayer', 'semana', 'mes', 'anio'] as const

type Fila = Datos['comparacion']['filas'][number]

// Los valores llegan sin formato: cada idioma les pone su coma o su punto. Nulo = sin dato.
function valorFila(f: Fila, v: string | null | undefined): string {
  if (v == null) return '—'
  if (f.fila === 'DefectoComun') return tc(v)
  if (f.fila === 'ColaMadc') return `${numero(v, 0)} min`
  return numero(v, f.fila === 'Llamados' ? 1 : 0)
}

// 3 · Predicción y comparación.
export function Prediccion({ turno, comparar, alComparar }: { turno: VistaTurno; comparar: string; alComparar: (c: string) => void }) {
  const { t } = useTranslation()
  const p = usePrediccion(turno, comparar)
  const c = useConteos(turno)
  if (!p.data || !c.data) return <div className="text-t-texto2">{t('comun.cargando')}</div>

  const d = p.data
  const tu = d.cabecera.turno
  const contra = t(`tablero.contra.${d.comparacion.contra}`)
  return (
    <div className={`flex flex-col gap-4 transition-opacity ${p.isPlaceholderData || p.isFetching ? 'opacity-80' : ''}`}>
      <div className="grid items-start gap-4 lg:grid-cols-[1.1fr_1fr]">
        <div className="flex flex-col gap-4">
          <Tarjeta titulo={tu.anterior ? t('tablero.comoTermino', { id: tu.id }) : t('tablero.comoVa')}
            sub={tu.anterior ? t('tablero.acumulados') : t('tablero.acumuladosSub')}>
            <Acumulado conteos={c.data} prediccion={d} />
          </Tarjeta>
          <div className="grid grid-cols-2 gap-3">
            <Cifra principal valor={d.turno.valor} etiqueta={tu.anterior ? t('tablero.carrosDelTurno', { id: tu.id }) : t('tablero.carrosAlFinal', { id: tu.id })}
              contexto={tu.anterior ? undefined : t('tablero.rangoRitmo', { min: d.turno.minimo, max: d.turno.maximo, ritmo: formato(d.ritmoPorHora) })} />
            <Cifra valor={d.dia.valor} etiqueta={t('tablero.carrosDia')}
              contexto={t('tablero.rangoDia', { min: d.dia.minimo, max: d.dia.maximo, como: tu.id === 'A' ? t('tablero.diaA') : t('tablero.diaB') })} />
          </div>
          {d.ayer && (
            <div className="border border-t-borde bg-g50 p-4 text-[15px]">
              <b>{t('tablero.acerto')}</b> {t('tablero.acertoTexto', {
                dia: fecha(`${d.ayer.dia}T12:00:00`, { weekday: 'long' }), pronostico: d.ayer.pronostico, min: d.ayer.minimo, max: d.ayer.maximo, real: d.ayer.real,
              })}
            </div>
          )}
        </div>

        <div className="flex flex-col gap-4">
          {!tu.anterior && <Tarjeta titulo={t('tablero.esperados')} sub={t('tablero.esperadosSub')}>
            <div className="flex flex-col">
              {d.defectosEsperados.length === 0 && <p className="text-sm text-t-texto2">{t('tablero.sinDefectosTodavia')}</p>}
              {d.defectosEsperados.map((e) => (
                <div key={`${e.base}${e.problema}`} className="flex items-center justify-between gap-3 border-t border-t-borde py-2.5">
                  <span><b className="block text-[15px]">{tc(e.problema)}</b><span className="text-[13px] text-t-texto2">{nombreBase(e.base)}</span></span>
                  <span className="text-lg font-extrabold whitespace-nowrap">{e.minimo === e.maximo ? e.minimo : t('tablero.aRango', { min: e.minimo, max: e.maximo })}</span>
                </div>
              ))}
            </div>
          </Tarjeta>}
          {d.masDeLoNormal.map((m) => (
            <section key={`${m.base}${m.problema}`} className="border border-t-rojo bg-t-tarjeta p-4">
              <p className="flex items-center gap-2 font-extrabold text-t-rojo"><CircleAlert size={18} aria-hidden />{t('tablero.masDeLoNormal')}</p>
              <p className="mt-1 text-[15px]">{t('tablero.van', { hoy: m.hoy, problema: tc(m.problema), base: nombreBase(m.base), normal: formato(m.normal) })}</p>
              <p className="mt-1 text-[15px]"><b className="bg-amarillo px-1 text-negro">{t('tablero.paraDecidir')}</b> {textoDe(m.paraDecidir)}</p>
            </section>
          ))}
          <Tarjeta titulo={t('tablero.compararCon')}>
            <div className="flex flex-wrap gap-1.5">
              {CONTRA.map((k) => (
                <button key={k} className="filtro" onClick={() => alComparar(k)} aria-pressed={comparar === k}>{t(`tablero.botonContra.${k}`)}</button>
              ))}
            </div>
            <p className="text-[13px] text-t-texto2">{d.comparacion.sinDato ? t('tablero.sinHistoria') : t('tablero.mismoTurno', { contra })}</p>
            <table className="w-full text-sm tabular-nums">
              <thead><tr className="text-left text-xs text-t-texto2"><th className="py-1 font-bold"></th><th className="font-bold">{t('tablero.hoy')}</th><th className="font-bold">{contra}</th><th className="font-bold"></th></tr></thead>
              <tbody>
                {d.comparacion.filas.map((f) => (
                  <tr key={f.fila} className="border-t border-t-borde align-top">
                    <td className="py-2 pr-2">{t(`tablero.filas.${f.fila}`)}</td>
                    <td className="py-2 pr-2 font-extrabold">{valorFila(f, f.hoy)}</td>
                    <td className="py-2 pr-2 text-t-texto2">{f.antes == null ? t('tablero.sinDato') : valorFila(f, f.antes)}</td>
                    <td className="py-2">{f.antes != null && f.fila !== 'DefectoComun' && <Cambio mejor={f.mejor} />}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Tarjeta>
        </div>
      </div>

      <LotesDelDiaTablero fecha={tu.anterior ? tu.dia : fechaPlanta()} />

    </div>
  )
}

// Carros notificados acumulados en el turno y, desde ahora, el pronóstico con su rango.
function Acumulado({ conteos, prediccion }: { conteos: Conteos; prediccion: Datos }) {
  const t = conteos.cabecera.turno
  const [medir, W] = useAncho()
  const H = 240, iz = 34, de = 64, ar = 16, ab = 26
  const dur = t.duracion
  const tope = Math.max(prediccion.turno.maximo, conteos.notificados, 10) * 1.12
  const X = (m: number) => iz + ((W - iz - de) * m) / dur
  const Y = (v: number) => ar + (H - ar - ab) * (1 - v / tope)
  const puntos: [number, number][] = [[0, 0]]
  let acum = 0
  conteos.porHora.forEach((h, i) => {
    if (h.real == null) return
    acum += h.real
    puntos.push([Math.min((i + 1) * 60, t.transcurridos), acum])
  })
  const ahora = t.transcurridos
  const marcas = [0, 50, 100, 150].filter((m) => m <= tope)
  const horas = Array.from({ length: Math.floor(dur / 120) + 1 }, (_, i) => i * 120)
  const inicio = new Date(t.inicio)
  const etiquetaHora = (m: number) => horaPlanta(new Date(inicio.getTime() + m * 60_000))
  const futuro = !t.anterior && ahora < dur

  return (
    <div ref={medir}>
      <svg viewBox={`0 0 ${W} ${H}`} className="block h-auto w-full" role="img"
        aria-label={`${i18n.t('tablero.acumuladosAria', { n: conteos.notificados })}${futuro ? `; ${i18n.t('tablero.pronosticoAria', { valor: prediccion.turno.valor, min: prediccion.turno.minimo, max: prediccion.turno.maximo })}` : ''}`}>
        {marcas.map((m) => (
          <g key={m}>
            <line x1={iz} x2={W - de} y1={Y(m)} y2={Y(m)} stroke="var(--color-t-borde)" />
            <text x={iz - 6} y={Y(m) + 4} textAnchor="end" fontSize={11} fill="var(--color-t-texto2)">{m}</text>
          </g>
        ))}
        {horas.map((m) => <text key={m} x={X(m)} y={H - 8} textAnchor="middle" fontSize={11} fill="var(--color-t-texto2)">{etiquetaHora(m)}</text>)}
        {futuro && (
          <>
            <polygon points={`${X(ahora)},${Y(conteos.notificados)} ${X(dur)},${Y(prediccion.turno.maximo)} ${X(dur)},${Y(prediccion.turno.minimo)}`} fill="color-mix(in srgb, var(--color-amarillo) 38%, transparent)" />
            <line x1={X(ahora)} y1={Y(conteos.notificados)} x2={X(dur)} y2={Y(prediccion.turno.valor)} stroke="var(--color-t-texto)" strokeWidth={2} strokeDasharray="7 6" />
            <line x1={X(ahora)} x2={X(ahora)} y1={ar} y2={H - ab} stroke="var(--color-t-borde)" />
            <text x={X(ahora)} y={ar - 2} textAnchor="middle" fontSize={11} fill="var(--color-t-texto2)">{i18n.t('tablero.ahora')}</text>
            <circle cx={X(dur)} cy={Y(prediccion.turno.valor)} r={5} fill="var(--color-amarillo)" stroke="var(--color-t-texto)" strokeWidth={2} />
            <text x={X(dur) + 9} y={Y(prediccion.turno.valor) + 4} fontSize={13} fontWeight={800} fill="var(--color-t-texto)">{prediccion.turno.valor}</text>
          </>
        )}
        <polyline points={puntos.map(([m, v]) => `${X(m)},${Y(v)}`).join(' ')} fill="none" stroke="var(--color-t-texto)" strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />
        <circle cx={X(puntos[puntos.length - 1][0])} cy={Y(conteos.notificados)} r={4.5} fill="var(--color-t-texto)" stroke="var(--color-blanco)" strokeWidth={2} />
        <text x={X(puntos[puntos.length - 1][0]) - 8} y={Y(conteos.notificados) - 10} textAnchor="end" fontSize={13} fontWeight={800} fill="var(--color-t-texto)">{conteos.notificados}</text>
      </svg>
    </div>
  )
}
