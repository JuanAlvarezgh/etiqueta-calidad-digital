import { Check } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate, useParams } from 'react-router'
import { useCarro, useRegistrarFicha } from '@/api/consultas'
import { useLista } from '@/api/catalogos'
import { CARGA_BATERIA, SISTEMAS } from '@/catalogo'
import { Descripcion, Sellos, TarjetaCarro } from '@/componentes/Carro'
import { useDestello } from '@/componentes/destelloContexto'
import { Cargando, MensajeError } from '@/componentes/Marco'
import { nombreDefecto } from '@/componentes/formato'
import { tc } from '@/i18n/textos'
import { horaPlanta } from '@/util/hora'

const CHEQUEOS = ['retoqueHecho', 'controlRealizado', 'sinDanos'] as const

// Ficha de validación de retoques (reverso de la hoja, formato R-301-SC72001). El recuperador MADC
// elige el sistema, marca los tres chequeos y pone su sello redondo: quedan recuperados todos los
// pendientes de ese sistema y los valida el inspector MADC con su sello cuadrado.
export function FichaMadc() {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const carro = useCarro(cabina)
  const ficha = useRegistrarFicha()
  const destello = useDestello()
  const [sistema, setSistema] = useState<string | null>(null)
  const [chequeos, setChequeos] = useState<Record<string, boolean>>({})
  const [piezas, setPiezas] = useState<string[]>([])
  const piezasIntervenidas = useLista('PiezasIntervenidas')
  if (carro.isPending) return <Cargando />
  if (!carro.data) return <MensajeError error={carro.error} />

  const c = carro.data
  const pendientes = c.defectos.filter((d) => d.estado === 'Pendiente')
  const porSistema = (s: string) => pendientes.filter((d) => d.sistema === s)
  const conPieza = pendientes.filter((d) => !d.sistema)
  const instruccion = SISTEMAS.find(([s]) => s === sistema)?.[1]
  const listo = !!sistema && porSistema(sistema).length > 0 && CHEQUEOS.every((k) => chequeos[k])

  const sellar = () => sistema && ficha.mutate({ cabina, sistema, piezasIntervenidas: piezas }, {
    onSuccess: () => {
      destello.mostrar(t('recuperador.sellado', { sello: 'R-M' }), t('ficha.faltaValidar', { sistema: tc(sistema), cabina }))
      setSistema(null)
      setChequeos({})
      setPiezas([])
    },
  })

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.05fr_1fr]">
      <div className="flex flex-col gap-3">
        <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/recuperador')}>‹ {t('ficha.carros')}</button>
        <TarjetaCarro carro={c} extra={<span className="text-[13px] text-g600">{t('ficha.diasEnPlanta', { count: c.diasEnPlanta })}</span>} />
        <h2 className="text-[17px] font-extrabold">{t('ficha.titulo')}</h2>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
          {SISTEMAS.map(([s]) => {
            const n = porSistema(s).length
            return (
              <button key={s} onClick={() => setSistema(s)} aria-pressed={sistema === s}
                className={`flex min-h-14 flex-col justify-center border px-2.5 py-2 text-left text-sm font-bold ${sistema === s ? 'border-negro bg-amarillo' : n ? 'border-rojo' : 'border-g400'}`}>
                {tc(s)}{n > 0 && <small className="text-[11px] font-semibold text-rojo">{t('carro.pendientes', { count: n })}</small>}
              </button>
            )
          })}
        </div>
        {conPieza.length > 0 && (
          <div className="caja caja-aviso text-sm">
            {t('ficha.deOtraBase', { lista: conPieza.map(nombreDefecto).join('; ') })}
            <button className="btn mt-2 w-full" onClick={() => ir(`/recuperador/carro/${cabina}`)}>{t('ficha.unoPorUno')}</button>
          </div>
        )}
      </div>

      <div className="flex flex-col gap-3">
        {sistema ? (
          <>
            <h2 className="titulo">{tc(sistema)}</h2>
            <div className="caja caja-gris"><b>{t('ficha.controlar')}</b><br />{tc(instruccion)}</div>
            {porSistema(sistema).map((d) => <div key={d.id} className="text-sm">· {tc(d.problema)}<Descripcion texto={d.descripcion} /></div>)}
            {porSistema(sistema).length === 0 && <div className="apagado">{t('ficha.sistemaSinPendientes')}</div>}
            {CHEQUEOS.map((k) => (
              <button key={k} onClick={() => setChequeos((x) => ({ ...x, [k]: !x[k] }))} aria-pressed={!!chequeos[k]}
                className="flex min-h-13 w-full items-center gap-3 border border-g400 bg-blanco p-3 text-left font-semibold">
                <span className={`grid h-6.5 w-6.5 shrink-0 place-items-center border-2 border-negro ${chequeos[k] ? 'bg-negro text-blanco' : ''}`}>
                  {chequeos[k] && <Check size={16} aria-hidden />}
                </span>
                {t(`ficha.chequeos.${k}`)}
              </button>
            ))}
            <div className="apagado">{t('ficha.piezasIntervenidas')}</div>
            <div className="flex flex-wrap gap-2">
              {piezasIntervenidas.map((p) => (
                <button key={p} aria-pressed={piezas.includes(p)} onClick={() => setPiezas((x) => (x.includes(p) ? x.filter((y) => y !== p) : [...x, p]))}
                  className={`btn min-h-12 px-3 py-1.5 ${piezas.includes(p) ? 'btn-acento' : ''}`}>{tc(p)}</button>
              ))}
            </div>
          </>
        ) : <div className="caja caja-gris">{t('ficha.elijaSistema')}</div>}

        <div className="caja caja-aviso">
          <b>{t('ficha.bateria')}</b> {t('ficha.bateriaRegla', {
            count: c.diasEnPlanta,
            accion: c.bateria === 'CambioDeBateria' ? tc(CARGA_BATERIA.CambioDeBateria) : t('ficha.cargar', { tiempo: tc(CARGA_BATERIA[c.bateria]) }),
          })}
        </div>
        <MensajeError error={ficha.error} />
        <button className="btn btn-prim btn-grande w-full" disabled={!listo || ficha.isPending} aria-busy={ficha.isPending} onClick={sellar}>
          {t('ficha.ponerSello')}
        </button>

        {c.ficha.length > 0 && (
          <>
            <h3 className="mt-2 text-[17px] font-extrabold">{t('ficha.sellos')}</h3>
            {c.ficha.map((f) => (
              <div key={`${f.sistema}-${f.hora}`} className="flex items-center gap-3 border-b border-g300 py-2 text-sm">
                <Sellos recuperacion={f.sello} />
                <span className="flex-1">{tc(f.sistema)}{f.piezasIntervenidas.length ? ` · ${f.piezasIntervenidas.map(tc).join(', ')}` : ''}</span>
                <span className="text-g600">{horaPlanta(f.hora)}</span>
              </div>
            ))}
          </>
        )}
      </div>
    </div>
  )
}
