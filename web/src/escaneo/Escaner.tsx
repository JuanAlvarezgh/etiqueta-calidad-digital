import { Keyboard, Nfc, ScanLine } from 'lucide-react'
import { useEffect, useLayoutEffect, useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { abrirAjustesNfc, estadoNfc, leerNfc, nfcSinToque, type EstadoNfc } from './nfc'
import { numeroTarjeta } from './numeroTarjeta'
import { useLectorTeclado } from './useLectorTeclado'

// Una sola pantalla para las cuatro formas de identificar el carro: cámara (QR), NFC, lector USB
// y, como último recurso, escribir el número que trae impreso la tarjeta.
// Sin NFC (nfc={false}) cuando el chip todavía no tiene nada grabado: al programar tarjetas, el número sale del QR.
export function Escaner({ alLeer, ocupado, nfc: conNfc = true, accion }: {
  alLeer: (tarjeta: string, uidNfc?: string) => void; ocupado?: boolean; nfc?: boolean; accion?: string
}) {
  const { t } = useTranslation()
  const video = useRef<HTMLVideoElement>(null)
  const [camara, setCamara] = useState<'iniciando' | 'activa' | 'no-disponible'>('iniciando')
  const [nfc, setNfc] = useState<'apagado' | 'esperando' | 'error'>('apagado')
  const [manual, setManual] = useState('')
  const [errorManual, setErrorManual] = useState(false)
  const alLeerRef = useRef(alLeer)
  useLayoutEffect(() => { alLeerRef.current = alLeer })

  useLectorTeclado((tarjeta) => alLeerRef.current(tarjeta), !ocupado)

  useEffect(() => {
    if (!video.current || !navigator.mediaDevices?.getUserMedia) {
      setCamara('no-disponible')
      return
    }
    let detener: (() => void) | undefined
    let vivo = true
    // La librería de QR pesa: se carga solo cuando se abre la cámara.
    const elemento = video.current
    import('./qr').then(({ escanearQr }) => escanearQr(elemento, (tarjeta) => alLeerRef.current(tarjeta)))
      .then((c) => {
        if (vivo) { setCamara('activa'); detener = () => c.stop() } else c.stop()
      })
      .catch(() => vivo && setCamara('no-disponible'))
    return () => { vivo = false; detener?.() }
  }, [])

  const nfcAbort = useRef<AbortController | null>(null)
  useEffect(() => () => nfcAbort.current?.abort(), [])
  const [lectorNfc, setLectorNfc] = useState<EstadoNfc | null>(null)
  // Se vuelve a mirar al regresar a la app: la persona pudo encender el NFC desde el ajuste.
  useEffect(() => {
    if (!conNfc) return
    let vivo = true
    const mirar = () => { if (document.visibilityState === 'visible') void estadoNfc().then((e) => vivo && setLectorNfc(e)) }
    mirar()
    document.addEventListener('visibilitychange', mirar)
    return () => { vivo = false; document.removeEventListener('visibilitychange', mirar) }
  }, [conNfc])
  const iniciarNfc = async () => {
    nfcAbort.current?.abort()
    nfcAbort.current = new AbortController()
    try {
      setNfc('esperando')
      await leerNfc((tarjeta, uid) => alLeerRef.current(tarjeta, uid), nfcAbort.current.signal, t('escaner.acerque'))
    } catch {
      setNfc('error')
    }
  }
  const iniciarNfcRef = useRef(iniciarNfc)
  useLayoutEffect(() => { iniciarNfcRef.current = iniciarNfc })
  useEffect(() => {
    if (lectorNfc === 'listo' && nfcSinToque()) void iniciarNfcRef.current()
  }, [lectorNfc])

  const enviarManual = (e: FormEvent) => {
    e.preventDefault()
    const tarjeta = numeroTarjeta(manual) ?? (/^\d{1,4}$/.test(manual.trim()) ? `T-${manual.trim().padStart(4, '0')}` : null)
    if (!tarjeta) { setErrorManual(true); return }
    setErrorManual(false)
    alLeer(tarjeta)
  }

  return (
    <div className="flex flex-col gap-3">
      <div>
        <h1 className="titulo">{t('linea.escaneeTitulo')}</h1>
        {/* Las formas de leer, a la vista: nadie tiene que adivinar que puede acercar la tarjeta o usar el lector. */}
        <ul className="mt-2 flex flex-wrap gap-1.5 text-[13px] font-bold">
          {camara !== 'no-disponible' && <li className="inline-flex items-center gap-1 border border-g400 px-2 py-1"><ScanLine size={15} aria-hidden />{t('linea.forma.qr')}</li>}
          {conNfc && lectorNfc === 'listo' && <li className="inline-flex items-center gap-1 border border-g400 px-2 py-1"><Nfc size={15} aria-hidden />{t('linea.forma.nfc')}</li>}
          <li className="inline-flex items-center gap-1 border border-g400 px-2 py-1"><Keyboard size={15} aria-hidden />{t('linea.forma.lector')}</li>
        </ul>
      </div>
      <div className="relative grid aspect-square max-h-[60vh] place-items-center overflow-hidden bg-[#16181b] text-[#c9cbd0]">
        {ocupado && (
          <div role="status" className="absolute inset-0 z-10 grid place-items-center bg-negro/80 text-center text-lg font-extrabold text-amarillo">{t('linea.abriendo')}</div>
        )}
        <video ref={video} className="absolute inset-0 h-full w-full object-cover" muted playsInline />
        <div className="relative aspect-square w-[62%] border-[3px] border-amarillo" />
        <div className="absolute inset-x-0 bottom-3.5 px-3 text-center text-[13px]">
          {camara === 'no-disponible' ? t('escaner.sinCamara') : t('escaner.apunte')}
        </div>
        {camara === 'iniciando' && <ScanLine className="absolute top-4 right-4 animate-pulse" aria-hidden />}
      </div>

      {lectorNfc === 'listo' && (nfcSinToque() && nfc === 'esperando' ? (
        <div className="caja caja-ok flex items-center gap-2 font-bold" role="status"><Nfc className="animate-pulse" aria-hidden /> {t('escaner.nfcListo')}</div>
      ) : (
        <button className={`btn w-full ${nfc === 'esperando' ? 'btn-acento' : ''}`} onClick={() => void iniciarNfc()} disabled={ocupado}>
          <Nfc aria-hidden /> {nfc === 'esperando' ? t('escaner.acerque') : t('escaner.leerNfc')}
        </button>
      ))}
      {lectorNfc === 'apagado' && (
        <div className="caja caja-aviso flex flex-wrap items-center justify-between gap-2 text-sm">
          <span>{t('escaner.nfcApagado')}</span>
          <button className="btn min-h-12 px-3 py-1.5" onClick={() => void abrirAjustesNfc()}><Nfc aria-hidden /> {t('escaner.activarNfc')}</button>
        </div>
      )}
      {nfc === 'error' && <div className="caja caja-aviso text-sm">{t('escaner.errorNfc')}</div>}

      <form onSubmit={enviarManual} className="flex gap-2">
        <label htmlFor="numero-tarjeta" className="sr-only">{t('escaner.numero')}</label>
        <input id="numero-tarjeta" className="campo" placeholder="T-0457" value={manual} inputMode="text" autoCapitalize="characters"
          onChange={(e) => setManual(e.target.value)} aria-invalid={errorManual} />
        <button className="btn shrink-0" disabled={ocupado || !manual.trim()}><Keyboard aria-hidden /> {accion ?? t('escaner.abrir')}</button>
      </form>
      {errorManual && <div className="text-sm text-rojo">{t('escaner.formato')}</div>}
    </div>
  )
}
