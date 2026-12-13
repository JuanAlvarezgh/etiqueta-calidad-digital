import { Check, ScanLine } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Route, Routes, useLocation, useNavigate, useParams } from 'react-router'
import { useCarro, useCarrosEnUbicacion, useCertificar, useLeerTarjeta, useReglas, type Carro } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { Chip, TarjetaCarro } from '@/componentes/Carro'
import { Cargando, Marco, MensajeError } from '@/componentes/Marco'
import { esAbierto, nombreDefecto } from '@/componentes/formato'
import { Escaner } from '@/escaneo/Escaner'
import { useLectorTeclado } from '@/escaneo/useLectorTeclado'
import i18n from '@/i18n'
import { tc } from '@/i18n/textos'
import type { Sesion } from '@/sesion/sesion'
import { horaPlanta } from '@/util/hora'

// Pagador final de Calidad MADC: revisa los 14 recuadros de la hoja y firma «puede ser entregado».
// Es la compuerta del reto: al certificar, el carro queda notificado y la tarjeta vuelve al buzón.
export function Pagador({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const leer = useLeerTarjeta()
  const { pathname } = useLocation()
  useLectorTeclado((tarjeta) => leer.mutate({ tarjeta }, { onSuccess: (c) => ir(`/pagador/carro/${c.cabina}`) }), !pathname.includes('/carro/'))
  return (
    <Marco sesion={sesion} titulo={t('roles.PagadorFinal')} conexion={conexion} ancho="tableta">
      <MensajeError error={leer.error} />
      <Routes>
        <Route index element={<Lista />} />
        <Route path="carro/:cabina" element={<Resumen />} />
        <Route path="certificado" element={<Certificado sesion={sesion} />} />
      </Routes>
    </Marco>
  )
}

function Lista() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const carros = useCarrosEnUbicacion('Madc')
  const leer = useLeerTarjeta()
  const [camara, setCamara] = useState(false)
  const listos = carros.data?.filter((c) => c.listo) ?? []
  const pendientes = carros.data?.filter((c) => !c.listo) ?? []
  return (
    <div className="grid items-start gap-5 md:grid-cols-2">
      <div className="flex flex-col gap-3">
        <h1 className="titulo">{t('pagador.listos')}</h1>
        {carros.isPending && <Cargando />}
        {carros.data && listos.length === 0 && <div className="caja caja-gris">{t('pagador.ningunoListo')}</div>}
        <div className="flex flex-col border-t border-g300">
          {listos.map((c) => (
            <button key={c.cabina} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100" onClick={() => ir(`/pagador/carro/${c.cabina}`)}>
              <div className="min-w-0 flex-1"><b className="block text-[15px]">{t('carro.cabina', { cabina: c.cabina })}</b>
                <span className="text-[13px] text-g600">{tc(c.modelo)} · {tc(c.color)} · {t('carro.tarjeta', { tarjeta: c.tarjeta })}</span></div>
              <Chip tono="verde">{t('pagador.listo')}</Chip>
            </button>
          ))}
        </div>
        {camara
          ? <><Escaner ocupado={leer.isPending} alLeer={(tarjeta, uidNfc) => leer.mutate({ tarjeta, uidNfc }, { onSuccess: (c) => ir(`/pagador/carro/${c.cabina}`) })} />
              <MensajeError error={leer.error} /></>
          : <button className="btn btn-prim btn-grande w-full" onClick={() => setCamara(true)}><ScanLine aria-hidden /> {t('comun.escanearCarro')}</button>}
      </div>
      <div className="flex flex-col gap-3">
        <h2 className="text-[17px] font-extrabold">{t('pagador.todaviaNo')}</h2>
        <div className="flex flex-col border-t border-g300">
          {pendientes.length === 0 && <div className="apagado py-3">{t('pagador.sinRecuperacion')}</div>}
          {pendientes.map((c) => (
            <button key={c.cabina} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100" onClick={() => ir(`/pagador/carro/${c.cabina}`)}>
              <div className="min-w-0 flex-1"><b className="block text-[15px]">{t('carro.cabina', { cabina: c.cabina })}</b>
                <span className="text-[13px] text-g600">{tc(c.modelo)} · {tc(c.color)}</span></div>
              {c.abiertos > 0 ? <Chip tono="rojo">{t('carro.pendientes', { count: c.abiertos })}</Chip> : <Chip tono="ambar">{t('pagador.faltaVobo')}</Chip>}
            </button>
          ))}
        </div>
      </div>
    </div>
  )
}

// Por qué todavía no se puede certificar, en el mismo orden y con los mismos textos que usa el servidor.
function motivoParaNoCertificar(c: Carro): string | null {
  if (c.certificacion) return i18n.t('servidor.carro.yaCertificado')
  const abiertos = c.defectos.filter((d) => esAbierto(d.estado)).length
  if (abiertos) return i18n.t('servidor.carro.certificarConPendientes', { count: abiertos })
  const falta = c.voBos.find((v) => !v.resultado)
  return falta ? i18n.t('servidor.carro.faltaVoBo', { recuadro: i18n.t(`recuadros.${falta.recuadro}`) }) : null
}

function Resumen() {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const carro = useCarro(cabina)
  const reglas = useReglas()
  const [marcados, setMarcados] = useState<string[]>([])
  const [firmando, setFirmando] = useState(false)
  if (carro.isPending) return <Cargando />
  if (!carro.data) return <MensajeError error={carro.error} />

  const c = carro.data
  const abiertos = c.defectos.filter((d) => esAbierto(d.estado))
  const motivo = motivoParaNoCertificar(c)
  // El chequeo viaja en español, como lo valida el servidor; en pantalla se lee en el idioma de la persona.
  const chequeo = reglas.data?.chequeoEntrega ?? []
  const completo = chequeo.length > 0 && chequeo.every((k) => marcados.includes(k))

  return (
    <div className="grid items-start gap-5 md:grid-cols-[1.1fr_1fr]">
      <div className="flex flex-col gap-3">
        <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/pagador')}>‹ {t('pagador.carros')}</button>
        {/* Lo primero que lee el pagador: si puede certificar o qué se lo impide, sin bajar hasta el final. */}
        {!c.certificacion && (motivo ? (
          <div role="status" className="border-2 border-rojo p-3.5">
            <b className="block text-lg text-rojo">{t('linea.pagador.bloqueado')}</b>
            <span className="text-sm">{t('linea.pagador.faltan', { recuadros: c.voBos.filter((v) => !v.resultado).length, defectos: abiertos.length })}</span>
          </div>
        ) : (
          <div role="status" className={`border-2 p-3.5 ${completo ? 'border-verde' : 'border-ambar'}`}>
            <b className={`block text-lg ${completo ? 'text-verde' : 'text-ambar'}`}>{completo ? t('linea.pagador.listo') : t('linea.pagador.casi')}</b>
            <span className="text-sm">{t('linea.pagador.chequeo', { hechos: marcados.length, de: chequeo.length })}</span>
          </div>
        ))}
        <TarjetaCarro carro={c} extra={<div className="text-[13px] leading-snug text-g600">VIN {c.vin}<br />{t('pagador.motor', { motor: c.motor ?? t('pagador.sinLeer') })}</div>} />
        <h2 className="text-[17px] font-extrabold">{t('pagador.recuadros')}</h2>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
          {c.voBos.map((v) => (
            <div key={v.recuadro} className={`flex items-center justify-between gap-2 border px-3 py-2.5 text-sm font-bold ${v.resultado === 'Ok' ? 'border-verde' : v.resultado === 'Nok' ? 'border-ambar' : 'border-rojo'}`}>
              <span>{t(`recuadros.${v.recuadro}`)}{v.resultado === 'Nok' && (
                <small className="block text-[11px] font-semibold text-ambar">NOK: {tc(v.detalle)} · {abiertos.length ? t('pagador.enMadc') : t('pagador.recuperadoMadc')}</small>
              )}</span>
              {v.resultado === 'Ok' ? <Check size={18} className="text-verde" aria-label="OK" /> : !v.resultado ? <Chip tono="rojo">{t('pagador.falta')}</Chip> : null}
            </div>
          ))}
        </div>
        {abiertos.length > 0 && (
          <>
            <h3 className="text-[17px] font-extrabold">{t('pagador.pendientes')}</h3>
            {abiertos.map((d) => <div key={d.id} className="caja caja-alerta text-sm">{nombreDefecto(d)}</div>)}
          </>
        )}
      </div>

      <div className="flex flex-col gap-3">
        <h2 className="text-[17px] font-extrabold">{t('pagador.chequeo')}</h2>
        {chequeo.map((k) => {
          const on = marcados.includes(k)
          return (
            <button key={k} aria-pressed={on} disabled={!!c.certificacion}
              onClick={() => setMarcados((m) => (on ? m.filter((x) => x !== k) : [...m, k]))}
              className="flex min-h-13 w-full items-center gap-3 border border-g400 bg-blanco p-3 text-left font-semibold">
              <span className={`grid h-6.5 w-6.5 shrink-0 place-items-center border-2 border-negro ${on ? 'bg-negro text-blanco' : ''}`}>{on && <Check size={16} aria-hidden />}</span>{tc(k)}
            </button>
          )
        })}
        {motivo && <div className="caja caja-alerta text-sm">{motivo}</div>}
        <button className="btn btn-ok btn-grande w-full" disabled={!!motivo || !completo} onClick={() => setFirmando(true)}>
          <Check aria-hidden /> {t('pagador.certificar')}
        </button>
      </div>
      {firmando && <Firma cabina={cabina} chequeo={marcados} alCancelar={() => setFirmando(false)} />}
    </div>
  )
}

// La firma reforzada: la contraseña otra vez, en la misma petición. Si no coincide, no certifica.
function Firma({ cabina, chequeo, alCancelar }: { cabina: string; chequeo: string[]; alCancelar: () => void }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const certificar = useCertificar()
  const [contrasena, setContrasena] = useState('')
  const firmar = (e: FormEvent) => {
    e.preventDefault()
    certificar.mutate({ cabina, contrasena, chequeo }, {
      onSuccess: (r) => ir('/pagador/certificado', { state: { cabina, tarjeta: r.tarjetaLiberada, hora: r.carro.certificacion?.hora } }),
      onError: () => setContrasena(''),
    })
  }
  return (
    <div className="fixed inset-0 z-40 grid place-items-center bg-negro/55 p-5" role="dialog" aria-modal="true" aria-labelledby="titulo-firma">
      <form onSubmit={firmar} className="flex w-full max-w-[440px] flex-col gap-3.5 border border-negro bg-blanco p-5.5">
        <h2 id="titulo-firma" className="titulo">{t('pagador.confirmeFirma')}</h2>
        <p className="apagado">{t('pagador.vaACertificar', { cabina })}</p>
        <label htmlFor="clave-firma" className="apagado">{t('ingreso.contrasena')}</label>
        <input id="clave-firma" type="password" className="campo" autoComplete="current-password" autoFocus value={contrasena} onChange={(e) => setContrasena(e.target.value)} />
        <MensajeError error={certificar.error} />
        <div className="flex gap-2.5">
          <button type="button" className="btn flex-1" onClick={alCancelar}>{t('comun.cancelar')}</button>
          <button className="btn btn-prim flex-1" disabled={!contrasena || certificar.isPending} aria-busy={certificar.isPending}>{t('pagador.firmar')}</button>
        </div>
      </form>
    </div>
  )
}

function Certificado({ sesion }: { sesion: Sesion }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const { state } = useLocation() as { state: { cabina: string; tarjeta: string | null; hora?: string } | null }
  if (!state) return <button className="btn btn-prim" onClick={() => ir('/pagador')}>{t('comun.volver')}</button>
  return (
    <div className="mx-auto flex w-full max-w-[560px] flex-col gap-3.5">
      <div className="border-2 border-verde p-4 text-center font-extrabold text-verde">
        <span className="block text-[28px] leading-tight">{t('pagador.certificada', { cabina: state.cabina })}</span>
        {sesion.nombre} · {t('roles.PagadorFinal')} · {horaPlanta(state.hora)}
      </div>
      {state.tarjeta && <div className="caja caja-aviso text-lg"><Trans t={t} i18nKey="pagador.tarjetaLiberada" values={{ tarjeta: state.tarjeta }} components={{ b: <b /> }} /></div>}
      <div className="caja caja-gris">{t('pagador.historialVin')}</div>
      <button className="btn btn-prim btn-grande w-full" onClick={() => ir('/pagador')}>{t('pagador.siguiente')}</button>
    </div>
  )
}
