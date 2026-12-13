import { FileUp, Trash2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useBorrarLote, useCargarSecuencial, useSecuencial } from '@/api/consultas'
import { MODELOS } from '@/catalogo'
import { Cargando, MensajeError } from '@/componentes/Marco'
import { fecha as formatoFecha, tc } from '@/i18n/textos'
import { fechaPlanta, sumarDias } from '@/util/hora'
import { leerFilas } from '@/util/secuencial'

export function CargarSecuencial() {
  const { t } = useTranslation()
  const [fecha, setFecha] = useState(() => sumarDias(fechaPlanta(), 1))
  const [turno, setTurno] = useState<'A' | 'B'>('A')
  const [texto, setTexto] = useState('')
  const [modelos, setModelos] = useState<Record<number, string>>({})
  const cargar = useCargarSecuencial()
  const filas = useMemo(() => leerFilas(texto), [texto])
  const conModelo = filas.map((f) => ({ ...f, modelo: modelos[f.n] ?? f.modelo }))
  const listas = conModelo.length > 0 && conModelo.every((f) => !f.error && f.modelo)
  const carros = conModelo.reduce((s, f) => s + (f.error ? 0 : f.cantidad), 0)

  const abrirArchivo = async (archivo: File | undefined) => { if (archivo) setTexto(await archivo.text()) }
  const enviar = () => listas && cargar.mutate(
    { fecha, turno, filas: conModelo.map((f) => ({ prefijo: f.prefijo, lote: f.lote, destino: f.destino, version: f.version, cantidad: f.cantidad, modelo: f.modelo })) },
    { onSuccess: () => { setTexto(''); setModelos({}) } })

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.1fr_1fr]">
      <div className="flex flex-col gap-3">
        <h1 className="titulo">{t('secuencial.titulo')}</h1>
        <p className="apagado -mt-1.5">{t('secuencial.explicacion')}</p>
        <div className="flex flex-wrap items-center gap-2">
          <label htmlFor="fecha-carga" className="apagado">{t('preparador.fecha')}</label>
          <input id="fecha-carga" type="date" className="campo min-h-11 w-auto py-1.5" value={fecha} onChange={(e) => e.target.value && setFecha(e.target.value)} />
          <div role="radiogroup" aria-label={t('secuencial.turno')} className="flex gap-1.5">
            {(['A', 'B'] as const).map((x) => (
              <button key={x} role="radio" aria-checked={turno === x} onClick={() => setTurno(x)}
                className={`btn min-h-12 px-3 py-1.5 ${turno === x ? 'border-negro bg-amarillo' : ''}`}>{t('comun.turno', { id: x })}</button>
            ))}
          </div>
        </div>
        <label htmlFor="filas-secuencial" className="font-bold">{t('secuencial.pegue')}</label>
        <textarea id="filas-secuencial" className="campo min-h-44 font-mono text-sm" spellCheck={false} value={texto}
          placeholder={'ABB\t1432\tCOL\t4X4\t4\nAOM 247 MEX KWID MY26 6A 4\nIB;2476;COL;LOGAN;4'} onChange={(e) => setTexto(e.target.value)} />
        <label className="btn w-full cursor-pointer">
          <FileUp aria-hidden /> {t('secuencial.subirCsv')}
          <input type="file" accept=".csv,.txt,.tsv,text/csv,text/plain" className="sr-only" onChange={(e) => void abrirArchivo(e.target.files?.[0])} />
        </label>

        {conModelo.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full border-collapse text-left text-sm">
              <thead><tr className="border-b border-negro">
                {['#', 'prefijo', 'lote', 'destino', 'version', 'cantidad', 'modelo', ''].map((c) => <th key={c} className="px-1.5 py-1.5 font-extrabold">{c && c !== '#' ? t(`secuencial.columnas.${c}`) : c}</th>)}
              </tr></thead>
              <tbody>
                {conModelo.map((f) => (
                  <tr key={f.n} className={`border-b border-g300 ${f.error || !f.modelo ? 'fila-error' : ''}`}>
                    <td className="px-1.5 py-1.5 text-g600">{f.n}</td>
                    <td className="px-1.5 font-bold">{f.prefijo}</td><td className="px-1.5 font-bold">{f.lote}</td>
                    <td className="px-1.5">{f.destino}</td><td className="px-1.5">{f.version}</td><td className="px-1.5">{Number.isNaN(f.cantidad) ? '' : f.cantidad}</td>
                    <td className="px-1.5">
                      <select aria-label={t('secuencial.modeloDeFila', { n: f.n })} className="min-h-9 border border-g400 bg-blanco px-1"
                        value={f.modelo ?? ''} onChange={(e) => setModelos((m) => ({ ...m, [f.n]: e.target.value }))}>
                        <option value="" disabled>{t('secuencial.elegirModelo')}</option>
                        {MODELOS.map((m) => <option key={m} value={m}>{tc(m)}</option>)}
                      </select>
                    </td>
                    <td className="px-1.5 text-xs font-bold text-rojo">{f.error ? t(`secuencial.errores.${f.error}`) : !f.modelo ? t('secuencial.errores.modelo') : ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <MensajeError error={cargar.error} />
        {cargar.isSuccess && !texto && (
          <div role="status" className="caja caja-ok">{t('secuencial.cargado', { lotes: cargar.data.lotes, carros: cargar.data.carros, primera: cargar.data.primeraCabina, ultima: cargar.data.ultimaCabina })}</div>
        )}
        <button className="btn btn-prim btn-grande w-full" disabled={!listas || cargar.isPending} aria-busy={cargar.isPending} onClick={enviar}>
          {conModelo.length ? t('secuencial.cargar', { lotes: conModelo.length, carros }) : t('secuencial.cargarVacio')}
        </button>
      </div>

      <LotesDelDia fecha={fecha} />
    </div>
  )
}

function LotesDelDia({ fecha }: { fecha: string }) {
  const { t } = useTranslation()
  const lotes = useSecuencial(fecha)
  const borrar = useBorrarLote()
  const [confirmar, setConfirmar] = useState<string | null>(null)
  return (
    <div>
      <h2 className="text-[17px] font-extrabold">{t('secuencial.cargados', { fecha: formatoFecha(`${fecha}T12:00:00-05:00`, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }) })}</h2>
      {lotes.isPending && <Cargando />}
      <MensajeError error={lotes.error ?? borrar.error} />
      {lotes.data?.length === 0 && <div className="apagado py-3">{t('secuencial.ninguno')}</div>}
      <div className="mt-2 flex flex-col border-t border-g300">
        {lotes.data?.map((l) => {
          const clave = `${l.prefijo} ${l.lote}`
          return (
            <div key={clave} className="flex min-h-13 flex-wrap items-center gap-2 border-b border-g300 px-1 py-2">
              <div className="min-w-0 flex-1">
                <b className="block text-[15px]">{clave} · {l.version} · {l.destino}</b>
                <span className="text-[13px] text-g600">{t('comun.turno', { id: l.turno })} · {tc(l.modelo)} · {t('secuencial.avance', { count: l.cantidad, asignados: l.asignados, certificados: l.certificados })}</span>
              </div>
              {l.asignados === 0 && (confirmar === clave ? (
                <span className="flex gap-1.5">
                  <button className="btn btn-peligro min-h-10 px-3 py-1" disabled={borrar.isPending} aria-busy={borrar.isPending}
                    onClick={() => borrar.mutate({ fecha, prefijo: l.prefijo, lote: l.lote }, { onSettled: () => setConfirmar(null) })}>{t('secuencial.siBorrar')}</button>
                  <button className="btn min-h-12 px-3 py-1" onClick={() => setConfirmar(null)}>{t('comun.cancelar')}</button>
                </span>
              ) : (
                <button className="grid h-10 w-10 place-items-center text-g600" aria-label={t('secuencial.borrar', { lote: clave })} onClick={() => setConfirmar(clave)}><Trash2 aria-hidden /></button>
              ))}
            </div>
          )
        })}
      </div>
    </div>
  )
}
