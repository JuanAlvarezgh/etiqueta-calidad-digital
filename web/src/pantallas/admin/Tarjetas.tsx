import { CircleCheck, Nfc } from 'lucide-react'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useRegistrarChip, useTarjetasConChip, type ChipRegistrado } from '@/api/admin'
import { Chip } from '@/componentes/Carro'
import { Cargando, MensajeError } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { abrirAjustesNfc, escucharChips, estadoNfc, grabarDireccion, sePuedeGrabar, type ChipCerca, type EstadoNfc } from '@/escaneo/nfc'
import { direccionPublica } from '@/nativo/plataforma'
import { vibrarConfirmacion, vibrarError } from '@/nativo/sentidos'

// Regrabar: el chip ya traía otro número y la persona confirmó que es la tarjeta del QR.
type Paso =
  | { paso: 'cual' }
  | { paso: 'grabar'; tarjeta: string; regrabar?: string }
  | { paso: 'comprobar'; tarjeta: string; chip: string }
  | { paso: 'lista'; resultado: ChipRegistrado }

interface Aviso { clave: string; datos?: Record<string, string> }

const PASOS = ['cual', 'grabar', 'comprobar'] as const
const direccionDe = (tarjeta: string) => `${direccionPublica()}/t/${tarjeta}`

// Programar una tarjeta recién impresa, desde la app de Android:
// 1) el número sale del QR impreso; 2) se graba en el chip la misma dirección del QR;
// 3) se vuelve a acercar para leer lo grabado y, si coincide, se registra el chip (con él se detectan copias).
export function Tarjetas() {
  const { t } = useTranslation()
  const lista = useTarjetasConChip()
  const registrar = useRegistrarChip()
  const [paso, setPaso] = useState<Paso>({ paso: 'cual' })
  const [aviso, setAviso] = useState<Aviso | null>(null)
  const [lector, setLector] = useState<EstadoNfc | null>(null)
  const [falloNfc, setFalloNfc] = useState(false)
  const grabable = sePuedeGrabar()

  // Se vuelve a mirar al regresar a la app: la persona pudo encender el NFC desde el ajuste.
  useEffect(() => {
    if (!grabable) return
    let vivo = true
    const mirar = () => { if (document.visibilityState === 'visible') void estadoNfc().then((e) => vivo && setLector(e)) }
    mirar()
    document.addEventListener('visibilitychange', mirar)
    return () => { vivo = false; document.removeEventListener('visibilitychange', mirar) }
  }, [grabable])

  const avisar = (clave: string, datos?: Record<string, string>) => { setAviso({ clave, datos }); vibrarError() }
  const ir = (siguiente: Paso) => { setAviso(null); setFalloNfc(false); setPaso(siguiente) }

  const pasoRef = useRef(paso)
  const chipsRef = useRef(lista.data)
  useLayoutEffect(() => { pasoRef.current = paso; chipsRef.current = lista.data })
  const ocupado = useRef(false)

  const alAcercar = async (c: ChipCerca) => {
    const p = pasoRef.current
    if (ocupado.current || p.paso === 'lista') return
    if (p.paso === 'cual') { avisar('primeroQr'); return }
    if (!c.chip) { avisar('sinChip'); return }
    ocupado.current = true
    try {
      if (p.paso === 'grabar') {
        if (c.bloqueada) { avisar('bloqueada'); return }
        const duena = chipsRef.current?.find((x) => x.chip === c.chip && x.numero !== p.tarjeta)
        if (duena) { avisar('chipDeOtra', { numero: duena.numero, tarjeta: p.tarjeta }); return }
        if (c.tarjeta && c.tarjeta !== p.tarjeta && c.tarjeta !== p.regrabar) { avisar('diceOtro', { otro: c.tarjeta, tarjeta: p.tarjeta }); return }
        try {
          await grabarDireccion(direccionDe(p.tarjeta))
        } catch {
          avisar('noGrabo')
          return
        }
        vibrarConfirmacion()
        ir({ paso: 'comprobar', tarjeta: p.tarjeta, chip: c.chip })
        return
      }
      if (c.chip !== p.chip) { avisar('otraTarjeta'); return }
      if (c.tarjeta !== p.tarjeta) {
        setPaso({ paso: 'grabar', tarjeta: p.tarjeta })
        avisar('noCoincide')
        return
      }
      try {
        const resultado = await registrar.mutateAsync({ numero: p.tarjeta, chip: c.chip })
        vibrarConfirmacion()
        ir({ paso: 'lista', resultado })
      } catch {
        vibrarError()
      }
    } finally {
      ocupado.current = false
    }
  }
  const alAcercarRef = useRef(alAcercar)
  useLayoutEffect(() => { alAcercarRef.current = alAcercar })

  // El NFC escucha mientras la pantalla está abierta: así Android no abre el navegador si se acerca una tarjeta
  // antes de tiempo. Solo se graba en el paso de grabar.
  const escuchando = lector === 'listo'
  useEffect(() => {
    if (!escuchando) return
    const control = new AbortController()
    escucharChips((c) => void alAcercarRef.current(c), control.signal).catch(() => setFalloNfc(true))
    return () => control.abort()
  }, [escuchando])

  const actual = paso.paso === 'lista' ? PASOS.length : PASOS.indexOf(paso.paso)

  return (
    <div className="grid items-start gap-6 md:grid-cols-[1.1fr_1fr]">
      <section className="flex flex-col gap-3" aria-labelledby="titulo-programar">
        <h1 id="titulo-programar" className="titulo">{t('admin.tarjetas.titulo')}</h1>
        <p className="apagado -mt-1.5">{t('admin.tarjetas.explicacion')}</p>

        {!grabable && <div className="caja caja-aviso">{t('admin.tarjetas.soloAndroid')}</div>}
        {grabable && lector === 'no-hay' && <div className="caja caja-aviso">{t('admin.tarjetas.sinNfc')}</div>}
        {grabable && lector === 'apagado' && (
          <div className="caja caja-aviso flex flex-wrap items-center justify-between gap-2 text-sm">
            <span>{t('escaner.nfcApagado')}</span>
            <button className="btn min-h-12 px-3 py-1.5" onClick={() => void abrirAjustesNfc()}><Nfc aria-hidden /> {t('escaner.activarNfc')}</button>
          </div>
        )}

        {grabable && lector === 'listo' && (
          <>
            <ol className="grid grid-cols-3 border border-g300 text-[13px] font-bold">
              {PASOS.map((k, i) => (
                <li key={k} aria-current={i === actual ? 'step' : undefined}
                  className={`flex items-center gap-1.5 px-2.5 py-2 ${i === actual ? 'bg-amarillo text-negro' : i < actual ? 'text-verde' : 'text-g600'}`}>
                  {i < actual ? <CircleCheck size={16} aria-hidden /> : <span aria-hidden>{i + 1}</span>}{t(`admin.tarjetas.pasos.${k}`)}
                </li>
              ))}
            </ol>

            {paso.paso === 'cual' && (
              <>
                <p className="font-bold">{t('admin.tarjetas.cual')}</p>
                <Escaner nfc={false} accion={t('admin.tarjetas.usar')} alLeer={(tarjeta) => { registrar.reset(); ir({ paso: 'grabar', tarjeta }) }} />
              </>
            )}

            {(paso.paso === 'grabar' || paso.paso === 'comprobar') && (
              <div className="flex flex-col items-center gap-3 border-2 border-negro p-5 text-center" role="status">
                <Nfc size={44} className="animate-pulse" aria-hidden />
                <b className="text-[34px] leading-none">{paso.tarjeta}</b>
                <p className="text-[17px] font-bold">
                  {paso.paso === 'grabar' ? t('admin.tarjetas.acerque') : t('admin.tarjetas.retire')}
                </p>
                <p className="apagado font-mono break-all">
                  {paso.paso === 'grabar' ? t('admin.tarjetas.seGraba', { direccion: direccionDe(paso.tarjeta) }) : t('admin.tarjetas.chip', { chip: paso.chip })}
                </p>
              </div>
            )}

            {aviso && (
              <div role="alert" className={`caja ${aviso.clave === 'diceOtro' ? 'caja-aviso' : 'caja-alerta'} flex flex-col gap-2 text-sm`}>
                <span>{t(`admin.tarjetas.avisos.${aviso.clave}`, aviso.datos)}</span>
                {aviso.clave === 'diceOtro' && paso.paso === 'grabar' && (
                  <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => { setPaso({ ...paso, regrabar: aviso.datos?.otro }); setAviso({ clave: 'acerqueOtraVez' }) }}>
                    {t('admin.tarjetas.grabarIgual')}
                  </button>
                )}
              </div>
            )}
            {falloNfc && <div className="caja caja-alerta text-sm">{t('admin.tarjetas.avisos.errorNfc')}</div>}
            <MensajeError error={registrar.error} />

            {(paso.paso === 'grabar' || paso.paso === 'comprobar') && (
              <button className="btn self-start" onClick={() => ir({ paso: 'cual' })}>{t('admin.tarjetas.otra')}</button>
            )}

            {paso.paso === 'lista' && (
              <div className="flex flex-col gap-3">
                <div role="status" className="caja caja-ok flex items-start gap-3">
                  <CircleCheck className="mt-0.5 h-8 w-8 shrink-0 text-verde" aria-hidden />
                  <div className="flex flex-col gap-0.5">
                    <b className="text-[19px]">{t('admin.tarjetas.lista', { tarjeta: paso.resultado.tarjeta.numero })}</b>
                    <span className="font-mono text-sm">{t('admin.tarjetas.chip', { chip: paso.resultado.tarjeta.chip })}</span>
                    {paso.resultado.nueva && <span className="text-sm">{t('admin.tarjetas.nueva')}</span>}
                    {paso.resultado.anterior && <span className="text-sm">{t('admin.tarjetas.anterior', { chip: paso.resultado.anterior })}</span>}
                  </div>
                </div>
                <button className="btn btn-prim btn-grande" onClick={() => ir({ paso: 'cual' })}>{t('admin.tarjetas.siguiente')}</button>
              </div>
            )}
          </>
        )}
      </section>

      <section className="flex flex-col gap-2" aria-labelledby="titulo-chips">
        <h2 id="titulo-chips" className="text-[17px] font-extrabold">{t('admin.tarjetas.registradas', { n: lista.data?.length ?? 0 })}</h2>
        {lista.isPending && <Cargando />}
        <MensajeError error={lista.error} />
        {lista.data?.length === 0 && <div className="caja caja-gris">{t('admin.tarjetas.ninguna')}</div>}
        <div className="flex flex-col border-t border-g300">
          {lista.data?.map((c) => (
            <div key={c.numero} className="flex min-h-13 items-center gap-3 border-b border-g300 px-1 py-2">
              <b className="w-20 shrink-0 text-[15px]">{c.numero}</b>
              <span className="min-w-0 flex-1 truncate font-mono text-[13px] text-g600">{c.chip}</span>
              <Chip tono={c.estado === 'Libre' ? 'verde' : c.estado === 'Asignada' ? 'azul' : 'rojo'}>{t(`admin.tarjetas.estados.${c.estado}`)}</Chip>
            </div>
          ))}
        </div>
      </section>
    </div>
  )
}
