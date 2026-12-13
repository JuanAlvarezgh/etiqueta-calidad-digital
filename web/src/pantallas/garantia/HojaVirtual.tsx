import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import type { Garantia, Recuadro, VoBo } from '@/api/consultas'
import { SISTEMAS } from '@/catalogo'
import { nombreBase } from '@/componentes/formato'
import i18n from '@/i18n'
import { fecha as formatoFecha, tc } from '@/i18n/textos'

// Etiqueta virtual: la misma hoja de papel, frente y reverso, con los dos sellos de cada defecto.
// Conserva el magenta de la hoja original para que calidad y garantía la reconozcan de inmediato.
// Se imprime en A4 o se guarda como PDF desde el navegador, sin dependencias.

const fecha = (t: string) => formatoFecha(t, { day: '2-digit', month: '2-digit', year: 'numeric' })
const hora = (t: string) => formatoFecha(t, { hour: 'numeric', minute: '2-digit', hourCycle: 'h23' })
const cuando = (t?: string | null) => (t ? `${fecha(t)} ${hora(t)}` : '')

export function HojaVirtual({ garantia }: { garantia: Garantia }) {
  const { t } = useTranslation()
  const c = garantia.carro
  const vb = (r: Recuadro) => c.voBos.find((v) => v.recuadro === r)!
  const alta = vb('Sanop').hora

  return (
    <div className="hoja flex flex-col gap-4 text-[11px] leading-snug text-[#8e0f42]">
      {/* ------------------------------------------------ Frente */}
      <section className="hoja-pagina border-2 border-magenta bg-[#fff] p-3">
        <Titulo>{t('hoja.frente')}</Titulo>
        <div className="grid grid-cols-2 border border-magenta sm:grid-cols-6">
          <Dato titulo={t('hoja.fecha')}>{alta ? fecha(alta) : '—'}</Dato>
          <Dato titulo={t('garantia.modelo')}>{tc(c.modelo)} · {tc(c.color)}</Dato>
          <Dato titulo={t('hoja.chasis')} ancho={2}><span className="codigo">{c.vin}</span></Dato>
          <Dato titulo={t('recuadros.Motor')}>{c.motor ?? '—'}</Dato>
          <Dato titulo={t('hoja.cabinaOrden')}><span className="codigo">{c.cabina} · {c.ordenFabricacion}</span></Dato>
        </div>
        <div className="mt-2 grid grid-cols-3 gap-2">
          <Evidencia titulo={t('hoja.pevEstatico')} v={vb('Pev')} />
          <Evidencia titulo={t('recuadros.Alineacion')} v={vb('Alineacion')} />
          <Evidencia titulo={t('recuadros.Rodaje')} v={vb('Rodaje')} />
        </div>
        <div className="mt-2 grid grid-cols-3 border border-magenta">
          {(['Soldadura', 'Pintura', 'Ensamble'] as const).map((b) => (
            <div key={b} className="flex min-h-48 flex-col border-r border-magenta p-2 last:border-r-0">
              <div className="mb-1.5 text-center text-[12px] font-extrabold uppercase">{nombreBase(b)}</div>
              <div className="flex flex-1 flex-col gap-1.5">
                {c.defectos.filter((d) => d.base === b).map((d) => (
                  <div key={d.id} className="flex items-center justify-between gap-1.5 border-b border-dotted border-magenta/50 pb-1">
                    <span>
                      <b className="text-[#1b1f2a]">{d.sistema ? tc(d.sistema) : `${d.pieza ?? ''} ${d.celda ?? ''}`}</b> {tc(d.problema)}
                      {d.estado === 'Anulado' && <em> ({t('estados.Anulado')})</em>}
                      {d.descripcion && <span className="block text-[10px] text-[#1b1f2a]/80 italic">«{d.descripcion}»</span>}
                    </span>
                    <Sellos recuperacion={d.selloRecuperacion} validacion={d.selloValidacion} />
                  </div>
                ))}
                {c.defectos.every((d) => d.base !== b) && <span className="text-[#8e0f42]/60">{t('hoja.sinDefectos')}</span>}
              </div>
              <VoBoCasilla titulo={t('inspector.voboDe', { base: nombreBase(b) })} v={vb(b)} />
            </div>
          ))}
        </div>
      </section>

      {/* ------------------------------------------------ Reverso */}
      <section className="hoja-pagina border-2 border-magenta bg-[#fff] p-3">
        <Titulo>{t('hoja.reverso')}</Titulo>
        <div className="grid grid-cols-3 gap-2">
          <Evidencia titulo={t('recuadros.Llaves')} v={vb('Llaves')}
            datos={vb('Llaves').datos?.split(';').map((x, i) => t('hoja.llave', { n: i + 1, codigo: x })).join(' · ')} />
          <Evidencia titulo={t('recuadros.Vigilancia')} v={vb('Vigilancia')} datos={planes(vb('Vigilancia'))} />
          <Evidencia titulo={t('recuadros.Sanop')} v={vb('Sanop')} />
        </div>
        <div className="mt-2 grid grid-cols-4 gap-2">
          {(['Pista', 'Guaje', 'Pesd', 'Madc'] as const).map((r) => <VoBoCasilla key={r} titulo={t('hoja.voboRecuadro', { recuadro: t(`recuadros.${r}`) })} v={vb(r)} recuadro />)}
        </div>

        <div className="mt-2 border border-magenta">
          <div className="border-b border-magenta p-1.5 text-center text-[12px] font-extrabold uppercase">{t('ficha.titulo')}</div>
          <table className="w-full border-collapse">
            <thead><tr className="text-left">
              <th className="border-b border-magenta p-1">{t('inspector.sistema')}</th><th className="border-b border-magenta p-1">{t('hoja.selloEntregas')}</th>
              <th className="border-b border-magenta p-1">{t('ficha.piezasIntervenidas')}</th><th className="border-b border-magenta p-1">{t('hoja.selloInspector')}</th>
            </tr></thead>
            <tbody>{SISTEMAS.map(([s]) => {
              const fichas = c.ficha.filter((f) => f.sistema === s)
              const validados = c.defectos.filter((d) => d.sistema === s && d.base === 'Madc' && d.selloValidacion)
              return (
                <tr key={s} className="border-b border-magenta/30">
                  <td className="p-1">{tc(s)}</td>
                  <td className="p-1">{fichas.length > 0 && <Sellos recuperacion={fichas[0].sello} />}</td>
                  <td className="p-1">{fichas.flatMap((f) => f.piezasIntervenidas).map(tc).join(', ')}</td>
                  <td className="p-1">{validados.length > 0 && <Sellos validacion={validados[0].selloValidacion} />}</td>
                </tr>
              )
            })}</tbody>
          </table>
        </div>

        <div className="mt-2 grid grid-cols-[2fr_1fr] border border-magenta">
          <div className="border-r border-magenta p-2">
            <div className="font-extrabold uppercase">{t('roles.PagadorFinal')}</div>
            {c.certificacion
              ? <p className="mt-1 text-[12px] text-[#1b1f2a]">{t('hoja.certifico')} <b>{c.certificacion.nombre}</b> · {cuando(c.certificacion.hora)}</p>
              : <p className="mt-1">{t('hoja.sinCertificar')}</p>}
          </div>
          <div className="p-2 text-[10px]">
            <div className="font-extrabold">{t('hoja.huella', { version: garantia.integridad.version })}</div>
            <div className="font-mono break-all text-[#1b1f2a]">{garantia.integridad.huella ?? '—'}</div>
          </div>
        </div>
        <p className="mt-1.5 text-[10px]">{t('hoja.pie')}</p>
      </section>
    </div>
  )
}

function Titulo({ children }: { children: ReactNode }) {
  return <div className="mb-2 text-center text-[13px] font-extrabold tracking-wide uppercase">{children}</div>
}

function Dato({ titulo, children, ancho = 1 }: { titulo: string; children: ReactNode; ancho?: number }) {
  return (
    <div className="min-w-0 border-r border-b border-magenta p-1.5 break-words last:border-r-0 sm:border-b-0" style={{ gridColumn: `span ${ancho}` }}>
      <div className="text-[9.5px] uppercase">{titulo}</div>
      <div className="font-bold text-[#1b1f2a]">{children}</div>
    </div>
  )
}

function Evidencia({ titulo, v, datos }: { titulo: string; v: VoBo; datos?: string }) {
  const extra = datos ?? legible(v.datos)
  return (
    <div className="border border-dashed border-magenta p-1.5">
      <div className="font-extrabold uppercase">{titulo}</div>
      {v.resultado ? (
        <>
          <div className="text-[#1b1f2a]"><b>{v.resultado === 'Ok' ? 'OK' : `NOK: ${tc(v.detalle)}`}</b>{extra && ` · ${extra}`}</div>
          <div className="text-[10px]">{v.usuario} · {cuando(v.hora)}</div>
        </>
      ) : <div>—</div>}
    </div>
  )
}

function VoBoCasilla({ titulo, v, recuadro }: { titulo: string; v: VoBo; recuadro?: boolean }) {
  const { t } = useTranslation()
  return (
    <div className={`mt-2 border border-magenta p-1.5 ${recuadro ? 'mt-0' : ''}`}>
      <div className="font-extrabold uppercase">{titulo}</div>
      {v.resultado ? (
        <div className="text-[#1b1f2a]">
          <b>{v.resultado === 'Ok' ? 'OK' : `NOK: ${tc(v.detalle)}`}</b>{v.resultado === 'Nok' && ` · ${t('pagador.recuperadoMadc')}`}
          <div className="text-[10px] text-[#8e0f42]">{v.usuario} · {cuando(v.hora)}</div>
        </div>
      ) : <div>—</div>}
    </div>
  )
}

// Los dos sellos de la hoja: redondo del recuperador (código del puesto) y cuadrado del inspector (OK + iniciales).
function Sellos({ recuperacion, validacion }: { recuperacion?: string | null; validacion?: string | null }) {
  return (
    <span className="inline-flex shrink-0 items-center gap-1">
      {recuperacion && <span className="grid h-8 w-8 place-items-center rounded-full border-2 border-[#1b1f2a] text-center text-[8px] leading-none font-extrabold text-[#1b1f2a]">{recuperacion}</span>}
      {validacion && <span className="border-2 border-[#1b1f2a] px-1 py-0.5 text-[9px] leading-none font-extrabold whitespace-nowrap text-[#1b1f2a]">{validacion}</span>}
    </span>
  )
}

// Los resultados de máquina llegan como JSON; en la hoja se leen como «medición: valor».
function legible(datos?: string | null) {
  if (!datos) return ''
  try {
    const o = JSON.parse(datos) as Record<string, string>
    return Object.entries(o).map(([k, v]) => `${tc(k)}: ${tc(v)}`).join(' · ')
  } catch {
    return tc(datos)
  }
}

function planes(v: VoBo) {
  if (v.resultado === 'Nok') return i18n.t('hoja.nokEn', { detalle: tc(v.detalle) })
  return legible(v.datos)
}
