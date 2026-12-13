import { ChevronDown, Download, Monitor, Nfc, Share, Smartphone, SquarePlus, Sun, Vibrate, WifiOff, type LucideIcon } from 'lucide-react'
import { useEffect, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { CodigoQr } from '@/componentes/CodigoQr'
import { IDIOMAS, cambiarIdioma } from '@/i18n'
import { fecha, numero } from '@/i18n/textos'
import { direccionPublica } from '@/nativo/plataforma'
import { Marca } from '@/componentes/Marca'

// Página pública para instalar la app, sin entrar: el enlace se comparte en la planta o va en un QR.
// Android instala la app nativa (APK, con NFC). En iPhone, Apple no permite instalar apps fuera de su
// tienda: se agrega la web a la pantalla de inicio y queda con su ícono, a pantalla completa.
// Abierta en un PC, muestra un QR para seguir en el celular.
const APK = '/descargas/etiqueta-calidad.apk'

type Sistema = 'android' | 'iphone'

function sistemaDelVisitante(): Sistema | 'pc' {
  const ua = navigator.userAgent
  if (/android/i.test(ua)) return 'android'
  if (/iphone|ipad|ipod/i.test(ua) || (ua.includes('Macintosh') && navigator.maxTouchPoints > 1)) return 'iphone'
  return 'pc'
}

// Tamaño y fecha del APK publicado, para que la persona sepa qué está bajando. Si no hay APK, se dice.
function useApk() {
  const [apk, setApk] = useState<{ estado: 'cargando' | 'lista' | 'falta'; bytes?: number; fecha?: string }>({ estado: 'cargando' })
  useEffect(() => {
    fetch(APK, { method: 'HEAD', cache: 'no-store' })
      .then((r) => setApk(r.ok
        ? { estado: 'lista', bytes: Number(r.headers.get('content-length')) || undefined, fecha: r.headers.get('last-modified') ?? undefined }
        : { estado: 'falta' }))
      .catch(() => setApk({ estado: 'lista' }))
  }, [])
  return apk
}

function Paso({ n, titulo, children }: { n: number; titulo: ReactNode; children: ReactNode }) {
  return (
    <li className="flex gap-3.5 border border-g300 p-4 md:flex-col md:gap-3">
      <span className="grid h-9 w-9 shrink-0 place-items-center bg-amarillo text-[17px] font-extrabold" aria-hidden>{n}</span>
      <div className="flex flex-col gap-1">
        <b className="flex flex-wrap items-center gap-1.5 text-[17px] leading-snug">{titulo}</b>
        <span className="text-[15px] text-g600">{children}</span>
      </div>
    </li>
  )
}

function Ventaja({ icono: Icono, titulo, children }: { icono: LucideIcon; titulo: string; children: ReactNode }) {
  return (
    <div className="flex gap-3">
      <Icono className="mt-0.5 shrink-0" size={22} aria-hidden />
      <div><b className="block">{titulo}</b><span className="text-[15px] text-g600">{children}</span></div>
    </div>
  )
}

function Android() {
  const { t } = useTranslation()
  const apk = useApk()
  const detalle = [
    apk.fecha && t('descarga.version', { fecha: fecha(apk.fecha, { day: 'numeric', month: 'short' }) }),
    apk.bytes && t('descarga.tamano', { mb: numero(apk.bytes / 1_000_000, 0) }),
    t('descarga.requisito'),
  ].filter(Boolean).join(' · ')
  return (
    <div className="flex flex-col gap-6 p-5 md:p-7">
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div>
          <h2 className="text-[22px] leading-tight font-extrabold">{t('descarga.androidTitulo')}</h2>
          <p className="apagado mt-1">{detalle}</p>
        </div>
        {apk.estado === 'falta'
          ? <div className="caja caja-aviso md:max-w-[340px]">{t('descarga.androidFalta')}</div>
          : <a className="btn btn-prim btn-grande w-full md:w-auto md:min-w-[320px]" href={APK} download><Download aria-hidden /> {t('descarga.androidBoton')}</a>}
      </div>
      <ol className="grid gap-3 md:grid-cols-3">
        <Paso n={1} titulo={t('descarga.androidPaso1Titulo')}>{t('descarga.androidPaso1')}</Paso>
        <Paso n={2} titulo={t('descarga.androidPaso2Titulo')}>{t('descarga.androidPaso2')}</Paso>
        <Paso n={3} titulo={t('descarga.androidPaso3Titulo')}>{t('descarga.androidPaso3')}</Paso>
      </ol>
      <div className="grid gap-4 border-t border-g300 pt-5 sm:grid-cols-2 md:grid-cols-4">
        <Ventaja icono={Nfc} titulo={t('descarga.ventajaNfc')}>{t('descarga.ventajaNfcTexto')}</Ventaja>
        <Ventaja icono={Vibrate} titulo={t('descarga.ventajaVibra')}>{t('descarga.ventajaVibraTexto')}</Ventaja>
        <Ventaja icono={Sun} titulo={t('descarga.ventajaPantalla')}>{t('descarga.ventajaPantallaTexto')}</Ventaja>
        <Ventaja icono={WifiOff} titulo={t('descarga.ventajaSinRed')}>{t('descarga.ventajaSinRedTexto')}</Ventaja>
      </div>
    </div>
  )
}

function Iphone() {
  const { t } = useTranslation()
  return (
    <div className="flex flex-col gap-6 p-5 md:p-7">
      <div>
        <h2 className="text-[22px] leading-tight font-extrabold">{t('descarga.iphoneTitulo')}</h2>
        <p className="apagado mt-1 max-w-[640px]">{t('descarga.iphoneExplica')}</p>
      </div>
      <ol className="grid gap-3 md:grid-cols-4">
        <Paso n={1} titulo={t('descarga.iphonePaso1Titulo')}>{t('descarga.iphonePaso1')}</Paso>
        <Paso n={2} titulo={<>{t('descarga.iphonePaso2Titulo')} <Share size={19} aria-label={t('descarga.compartir')} /></>}>{t('descarga.iphonePaso2')}</Paso>
        <Paso n={3} titulo={<>{t('descarga.iphonePaso3Titulo')} <SquarePlus size={19} aria-hidden /></>}>{t('descarga.iphonePaso3')}</Paso>
        <Paso n={4} titulo={t('descarga.iphonePaso4Titulo')}>{t('descarga.iphonePaso4')}</Paso>
      </ol>
      <p className="caja caja-gris text-[15px]">{t('descarga.iphoneNfc')}</p>
    </div>
  )
}

// En el PC no se instala nada: un QR lleva esta misma página al celular.
function AbrirEnCelular() {
  const { t } = useTranslation()
  const direccion = `${direccionPublica()}/descargar`
  return (
    <section className="flex flex-col items-center gap-5 border border-g300 bg-blanco p-5 sm:flex-row md:p-7" aria-labelledby="titulo-pc">
      <div className="shrink-0 border border-g300 p-2.5"><CodigoQr texto={direccion} tamano={156} etiqueta={t('descarga.pcQr')} /></div>
      <div className="flex flex-col gap-1.5">
        <h2 id="titulo-pc" className="flex items-center gap-2 text-[22px] leading-tight font-extrabold"><Monitor aria-hidden /> {t('descarga.pcTitulo')}</h2>
        <p className="text-[17px]">{t('descarga.pcExplica')}</p>
        <p className="apagado font-mono break-all">{direccion}</p>
      </div>
    </section>
  )
}

function Pregunta({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <details className="group border-b border-g300 last:border-b-0">
      <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 py-3 font-bold [&::-webkit-details-marker]:hidden">
        {titulo}<ChevronDown className="shrink-0 transition-transform group-open:rotate-180" aria-hidden />
      </summary>
      <p className="pb-4 text-[15px] text-g600">{children}</p>
    </details>
  )
}

export function PantallaDescarga() {
  const { t, i18n } = useTranslation()
  const visitante = sistemaDelVisitante()
  const [elegido, setElegido] = useState<Sistema>(visitante === 'iphone' ? 'iphone' : 'android')
  const pestana = (s: Sistema, Icono: LucideIcon, texto: string) => (
    <button role="tab" aria-selected={elegido === s} onClick={() => setElegido(s)}
      className={`flex min-h-14 items-center justify-center gap-2 text-[17px] font-bold ${elegido === s ? 'shadow-[inset_0_-4px_0_#efdf00]' : 'text-g600'}`}>
      <Icono size={20} aria-hidden /> {texto}
    </button>
  )

  return (
    <div className="min-h-full bg-blanco">
      <header className="border-b border-g300">
        <div className="mx-auto flex max-w-[960px] flex-col gap-6 px-5 pt-5 pb-8">
          <div className="flex items-center justify-between gap-3">
            <Marca className="h-9 w-auto aspect-[2/3]" />
            <label className="flex items-center gap-2 text-sm">
              <span className="sr-only">{t('ingreso.idioma')}</span>
              <select className="min-h-10 border border-g400 bg-blanco px-2" value={i18n.language} onChange={(e) => cambiarIdioma(e.target.value)}>
                {IDIOMAS.map((i) => <option key={i.id} value={i.id}>{i.etiqueta}</option>)}
              </select>
            </label>
          </div>
          <div className="flex items-center gap-4">
            <img src="/icono-192.png" alt="" className="h-16 w-16 shrink-0 md:h-20 md:w-20" />
            <div>
              <p className="mb-1 inline-block bg-amarillo px-1.5 text-sm font-bold">{t('descarga.marca')}</p>
              <h1 className="text-[28px] leading-[1.05] font-extrabold md:text-[40px]">{t('descarga.titulo')}</h1>
            </div>
          </div>
          <p className="max-w-[640px] text-[17px] text-g600">{t('descarga.explica')}</p>
        </div>
      </header>

      <main className="mx-auto flex max-w-[960px] flex-col gap-4 px-4 pt-5 pb-10">
        {visitante === 'pc' && <AbrirEnCelular />}
        <section className="border border-g300 bg-blanco">
          <div role="tablist" aria-label={t('descarga.elija')} className="grid grid-cols-2 border-b border-g300">
            {pestana('android', Smartphone, 'Android')}
            {pestana('iphone', Smartphone, 'iPhone')}
          </div>
          <div role="tabpanel">{elegido === 'android' ? <Android /> : <Iphone />}</div>
        </section>
        <section className="border border-g300 bg-blanco px-5 py-2 md:px-7" aria-labelledby="titulo-preguntas">
          <h2 id="titulo-preguntas" className="sr-only">{t('descarga.preguntas')}</h2>
          <Pregunta titulo={t('descarga.porQueTienda')}>{t('descarga.porQueTiendaRespuesta')}</Pregunta>
          <Pregunta titulo={t('descarga.playProtect')}>{t('descarga.playProtectRespuesta')}</Pregunta>
          <Pregunta titulo={t('descarga.actualizar')}>{t('descarga.actualizarRespuesta')}</Pregunta>
        </section>
        <a className="btn self-start" href="/">{t('descarga.usarWeb')}</a>
      </main>
    </div>
  )
}
