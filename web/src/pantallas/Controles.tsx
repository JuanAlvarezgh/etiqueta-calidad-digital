import { Check, ScanLine } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useEffect, useRef } from 'react'
import { Route, Routes, useNavigate, useParams, useSearchParams } from 'react-router'
import { useDarVoBo, useLeerTarjeta, type Carro } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { useLista } from '@/api/catalogos'
import { PUESTOS, puestoDeCuenta, type Puesto } from '@/catalogo'
import { Chip, TarjetaCarro } from '@/componentes/Carro'
import { useDestello } from '@/componentes/destelloContexto'
import { Marco, MensajeError } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { carroEnCache } from '@/escaneo/useAbrirCarro'
import { tc } from '@/i18n/textos'
import { GuardadoLocal } from '@/sinred/envio'
import { useQueryClient } from '@tanstack/react-query'
import type { Sesion } from '@/sesion/sesion'
import { guardarLocal, leerLocal } from '@/util/dispositivo'

// Recuadros que se ven en la fila de Vo. Bo. de controles: desde la identificación SANOP hasta los planes.
const FILA: Carro['voBos'][number]['recuadro'][] = ['Sanop', 'Motor', 'Llaves', 'Pev', 'Alineacion', 'Rodaje', 'Pista', 'Guaje', 'Pesd', 'Vigilancia']

// Controles finales: seis puestos distintos, uno detrás del otro, más los datos del carro en Ensamble.
// Cada recuadro de la hoja es un puesto, y la pantalla cambia según el tipo de recuadro.
export function Controles({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  return (
    <Marco sesion={sesion} titulo={t('roles.ControlFinal')} conexion={conexion} ancho="tableta">
      <Routes>
        <Route index element={<ElegirPuesto puestoPropio={sesion.puesto} />} />
        <Route path=":puesto" element={<EnElPuesto />} />
      </Routes>
    </Marco>
  )
}

function ElegirPuesto({ puestoPropio }: { puestoPropio: string | null | undefined }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const ultimo = leerLocal('puestoControl')
  const [buscar] = useSearchParams()
  const grupos: Puesto['grupo'][] = ['ensamble', 'finales']
  // Si llegó desde el QR sin puesto elegido, la tarjeta se lleva al puesto que escoja.
  const desdeQr = buscar.get('tarjeta')
  const elegir = (id: string, solo = false) => { guardarLocal('puestoControl', id); ir(`/controles/${id}${desdeQr ? `?tarjeta=${desdeQr}` : ''}`, { replace: solo }) }
  // La tableta manda: si ya tiene puesto, se respeta (la persona pudo rotar). Si no tiene, se abre el puesto
  // de la persona sin preguntar; la cuenta de relevo, sin puesto propio, elige en la lista.
  const propio = ultimo ? undefined : puestoDeCuenta(puestoPropio)
  useEffect(() => { if (propio) elegir(propio, true) })
  if (propio) return null
  return (
    <>
      <h1 className="titulo">{t('controles.quePuesto')}</h1>
      <p className="apagado -mt-2">{t('controles.recuerda')}</p>
      {grupos.map((g) => (
        <section key={g} className="flex flex-col gap-2.5">
          <h2 className="text-[17px] font-extrabold">{t(`controles.grupos.${g}`)}</h2>
          <div className="grid grid-cols-2 gap-2.5 md:grid-cols-4">
            {PUESTOS.filter((p) => p.grupo === g).map((p, i) => (
              <button key={p.id} onClick={() => elegir(p.id)}
                className={`flex min-h-21 flex-col justify-between border p-3 text-left text-[17px] font-extrabold ${ultimo === p.id ? 'border-negro bg-amarillo' : 'border-negro bg-blanco'}`}>
                {g === 'finales' && p.tipo !== 'plan' ? `${i + 1}. ` : ''}{tc(p.nombre)}
                <small className="text-xs font-semibold text-g600">{t(`controles.tipos.${p.tipo}`)} · {tc(p.cara)}</small>
              </button>
            ))}
          </div>
        </section>
      ))}
    </>
  )
}

function EnElPuesto() {
  const { t } = useTranslation()
  const { puesto: id } = useParams()
  const ir = useNavigate()
  const puesto = PUESTOS.find((p) => p.id === id)
  const leer = useLeerTarjeta()
  const cliente = useQueryClient()
  const [carro, setCarro] = useState<Carro | null>(null)
  const [buscar, setBuscar] = useSearchParams()

  const leerTarjeta = (tarjeta: string, uidNfc?: string) => {
    const conocido = carroEnCache(cliente, tarjeta)
    leer.mutate({ tarjeta, uidNfc, cabina: conocido?.cabina }, {
      onSuccess: setCarro,
      // Sin red: si el carro ya pasó por esta tableta se trabaja con lo que se tiene; el registro queda en la cola.
      onError: (e) => { if (e instanceof GuardadoLocal && conocido) setCarro(conocido) },
    })
  }

  // Llegó desde el QR de la tarjeta: se lee una sola vez y se abre el carro.
  const desdeQr = buscar.get('tarjeta')
  const leido = useRef(false)
  useEffect(() => {
    if (!desdeQr || leido.current || !puesto) return
    leido.current = true
    leerTarjeta(desdeQr)
    setBuscar({}, { replace: true })
  })

  if (!puesto) return <button className="btn" onClick={() => ir('/controles')}>{t('controles.elegirPuesto')}</button>

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1fr_1.1fr]">
      <div className="flex flex-col gap-3">
        <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/controles')}>‹ {t('controles.puestos')}</button>
        <h1 className="titulo">{tc(puesto.nombre)}</h1>
        <div className="flex flex-wrap items-center gap-2">
          <Chip tono="neutro">{t(`controles.tipos.${puesto.tipo}`)}</Chip><span className="apagado">{t('controles.recuadroDel', { cara: tc(puesto.cara) })}</span>
        </div>
        {carro ? (
          <>
            <TarjetaCarro carro={carro} extra={<button className="btn min-h-12 px-3 py-1.5" onClick={() => setCarro(null)}>{t('controles.otroCarro')}</button>} />
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
              {FILA.map((r) => {
                const v = carro.voBos.find((x) => x.recuadro === r)!
                const tono = v.resultado === 'Ok' ? 'border-verde' : v.resultado === 'Nok' ? 'border-rojo' : 'border-g300'
                return (
                  <div key={r} className={`flex items-center justify-between gap-2 border px-2.5 py-2 text-xs font-bold ${tono} ${r === puesto.id ? 'bg-amarillo' : ''}`}>
                    {t(`recuadros.${r}`)}{v.resultado === 'Ok' ? <Check size={16} aria-label="OK" /> : v.resultado === 'Nok' ? <span className="text-rojo">NOK</span> : null}
                  </div>
                )
              })}
            </div>
          </>
        ) : (
          <>
            <div className="caja caja-gris">{t('controles.escaneeLlego')}</div>
            <Escaner ocupado={leer.isPending} alLeer={leerTarjeta} />
            <MensajeError error={leer.error} />
          </>
        )}
      </div>
      <div className="flex flex-col gap-3">
        {carro
          ? <Formulario key={`${carro.cabina}-${puesto.id}`} puesto={puesto} carro={carro} alTerminar={() => setCarro(null)} />
          : <div className="caja caja-gris"><ScanLine className="mb-2" aria-hidden />{t('controles.conLector')}</div>}
      </div>
    </div>
  )
}

function Formulario({ puesto, carro, alTerminar }: { puesto: Puesto; carro: Carro; alTerminar: () => void }) {
  const { t } = useTranslation()
  const voBo = useDarVoBo()
  const destello = useDestello()
  const [lecturas, setLecturas] = useState<string[]>(() => (puesto.etiquetas ?? []).map(() => ''))
  const [resultado, setResultado] = useState<'Ok' | 'Nok' | null>(null)
  const [anomalia, setAnomalia] = useState<string | null>(null)
  const [planes, setPlanes] = useState<Record<string, 'Ok' | 'Nok'>>({})
  const lista = useLista(puesto.lista)
  const nombre = tc(puesto.nombre)

  const enviar = (r: 'Ok' | 'Nok', detalle?: string, datos?: string) =>
    voBo.mutate({ cabina: carro.cabina, recuadro: puesto.id, resultado: r, detalle, datos }, {
      onSuccess: () => {
        destello.mostrar(`${nombre} · ${r === 'Ok' ? 'OK' : 'NOK'}`, r === 'Nok' ? t('controles.quedaPendiente') : t('carro.cabina', { cabina: carro.cabina }))
        alTerminar()
      },
    })

  // Solo se arma cuando el puesto tiene NOK (máquina o Vo. Bo.); los de dato y lista no lo usan.
  const nok = () => (
    <>
      <h3 className="text-[17px] font-extrabold">{puesto.tipo === 'maquina' ? t('controles.queMedicion') : t('controles.queAnomalia')}</h3>
      <div className="flex flex-col gap-2">
        {(puesto.tipo === 'maquina' ? (puesto.resultados ?? []).map(([m]) => m) : lista).map((a) => (
          <button key={a} onClick={() => setAnomalia(a)} aria-pressed={anomalia === a}
            className={`min-h-13 border p-3.5 text-left font-semibold ${anomalia === a ? 'border-negro bg-amarillo font-extrabold' : 'border-g400'}`}>{tc(a)}</button>
        ))}
      </div>
      <div className="apagado">{t('controles.quedaPendienteFrase')}</div>
      <button className="btn btn-peligro btn-grande w-full" disabled={!anomalia || voBo.isPending} aria-busy={voBo.isPending} onClick={() => enviar('Nok', anomalia!)}>{t('controles.registrarNok')}</button>
    </>
  )

  return (
    <>
      {puesto.tipo === 'dato' && (
        <>
          <div className="caja caja-gris">{puesto.id === 'Motor' ? t('controles.motor') : t('controles.llaves')}</div>
          {puesto.etiquetas!.map((e, i) => (
            <div key={e} className="flex flex-col gap-1.5">
              <label className="apagado" htmlFor={`lectura-${i}`}>{tc(e)}</label>
              <div className="flex gap-2">
                <input id={`lectura-${i}`} className="campo" value={lecturas[i]} placeholder={t('controles.escaneeCodigo')}
                  onChange={(ev) => setLecturas((l) => l.map((x, j) => (j === i ? ev.target.value : x)))} />
                <button className="btn btn-acento shrink-0" onClick={() => setLecturas((l) => l.map((x, j) => (j === i ? simularLectura(puesto.id, carro) : x)))}>{t('controles.simular')}</button>
              </div>
            </div>
          ))}
          <button className="btn btn-prim btn-grande w-full" disabled={lecturas.some((l) => !l.trim()) || voBo.isPending} aria-busy={voBo.isPending}
            onClick={() => enviar('Ok', undefined, lecturas.map((l) => l.trim()).join(';'))}>{t('controles.registrar')}</button>
        </>
      )}

      {puesto.tipo === 'maquina' && (
        <>
          <div className="caja caja-gris">{t('controles.maquina')}</div>
          <table className="w-full border-collapse text-sm">
            <thead><tr className="text-left text-xs text-g600">
              <th className="border-b border-g300 p-2">{t('controles.medicion')}</th><th className="border-b border-g300 p-2">{t('controles.valor')}</th>
              <th className="border-b border-g300 p-2">{t('controles.resultado')}</th>
            </tr></thead>
            <tbody>{puesto.resultados!.map(([m, v]) => (
              <tr key={m}><td className="border-b border-g300 p-2">{tc(m)}</td><td className="border-b border-g300 p-2">{tc(v)}</td>
                <td className="border-b border-g300 p-2">{resultado === 'Nok' && anomalia === m ? <Chip tono="rojo">NOK</Chip> : <Chip tono="verde">OK</Chip>}</td></tr>
            ))}</tbody>
          </table>
          <div className="apagado">{t('controles.ejemplo')}</div>
          <div className="flex gap-2.5">
            <button className="btn btn-ok btn-grande flex-1" disabled={voBo.isPending} aria-busy={voBo.isPending}
              onClick={() => enviar('Ok', undefined, JSON.stringify(Object.fromEntries(puesto.resultados!)))}><Check aria-hidden /> {t('controles.confirmarOk')}</button>
            <button className={`btn btn-grande flex-1 ${resultado === 'Nok' ? 'btn-peligro' : ''}`} onClick={() => setResultado('Nok')}>NOK</button>
          </div>
          {resultado === 'Nok' && nok()}
        </>
      )}

      {puesto.tipo === 'vobo' && (
        <>
          <div className="flex gap-2.5">
            <button className={`btn btn-grande flex-1 ${resultado === 'Ok' ? 'btn-ok' : ''}`} onClick={() => { setResultado('Ok'); setAnomalia(null) }}><Check aria-hidden /> OK</button>
            <button className={`btn btn-grande flex-1 ${resultado === 'Nok' ? 'btn-peligro' : ''}`} onClick={() => setResultado('Nok')}>NOK</button>
          </div>
          {resultado === 'Ok' && <button className="btn btn-prim btn-grande w-full" disabled={voBo.isPending} aria-busy={voBo.isPending} onClick={() => enviar('Ok')}>{t('controles.darVobo')}</button>}
          {resultado === 'Nok' && nok()}
        </>
      )}

      {puesto.tipo === 'plan' && (
        <>
          <div className="caja caja-gris">{t('controles.planes')}</div>
          {lista.map((p) => (
            <div key={p} className="caja">
              <b>{tc(p)}</b>
              <div className="mt-2 flex gap-2.5">
                <button className={`btn min-h-12 flex-1 ${planes[p] === 'Ok' ? 'btn-ok' : ''}`} onClick={() => setPlanes((x) => ({ ...x, [p]: 'Ok' }))}>OK</button>
                <button className={`btn min-h-12 flex-1 ${planes[p] === 'Nok' ? 'btn-peligro' : ''}`} onClick={() => setPlanes((x) => ({ ...x, [p]: 'Nok' }))}>NOK</button>
              </div>
            </div>
          ))}
          <button className="btn btn-prim btn-grande w-full" disabled={lista.length === 0 || lista.some((p) => !planes[p]) || voBo.isPending} aria-busy={voBo.isPending}
            onClick={() => {
              const malos = lista.filter((p) => planes[p] === 'Nok')
              enviar(malos.length ? 'Nok' : 'Ok', malos.length ? malos.join(' · ') : undefined, JSON.stringify(planes))
            }}>{t('controles.registrar')}</button>
        </>
      )}
      <MensajeError error={voBo.error} />
    </>
  )
}

// Para la demo sin lector de etiquetas: genera un código con el formato de la planta.
function simularLectura(puesto: Puesto['id'], carro: Carro) {
  if (puesto === 'Motor') return `M-${String(carro.secuencia).slice(-5)}`
  return `4F${(carro.secuencia % 256).toString(16).toUpperCase().padStart(2, '0')}`
}
