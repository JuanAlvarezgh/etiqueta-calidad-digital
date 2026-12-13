import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorApi } from '@/api/cliente'
import { cambiarIdioma, IDIOMAS } from '@/i18n'
import { SERVIDOR, cambiarServidor, esNativa } from '@/nativo/plataforma'
import { VERSION_APP } from '@/nativo/version'
import { guardarLocal, leerLocal } from '@/util/dispositivo'
import { Marca } from '@/componentes/Marca'
import { horaPlanta } from '@/util/hora'
import { cierreDeSesion, turnoVencido, ultimoUsuario, useIniciarSesion, useTurno } from './sesion'

export function PantallaIngreso() {
  const { t, i18n } = useTranslation()
  const turno = useTurno()
  const iniciar = useIniciarSesion()
  const [usuario, setUsuario] = useState(ultimoUsuario)
  const [contrasena, setContrasena] = useState('')
  const [idioma, setIdioma] = useState(i18n.language)
  // Se recuerda en el dispositivo: quien la marca una vez no tiene que volver a hacerlo.
  const [mantener, setMantener] = useState(() => leerLocal('mantenerCuenta') === '1')
  const vencido = turnoVencido()
  const cierre = cierreDeSesion()

  const enviar = (e: FormEvent) => {
    e.preventDefault()
    guardarLocal('mantenerCuenta', mantener ? '1' : '0')
    iniciar.mutate({ usuario, contrasena, idioma, mantener }, { onError: () => setContrasena('') })
  }

  const error = iniciar.error instanceof ErrorApi ? iniciar.error.texto : iniciar.error ? t('ingreso.sinRed') : null
  const tu = turno.data

  return (
    <main className="relative flex min-h-full items-center justify-center bg-blanco p-4 pt-20">
      <form onSubmit={enviar} className="flex w-full max-w-[420px] flex-col gap-2.5 border border-g300 bg-blanco p-6">
        <Marca className="mb-1.5 h-11 w-auto aspect-[2/3] self-start" />
        <h1 className="titulo">{t('ingreso.titulo')}</h1>

        <label htmlFor="usuario" className="apagado mt-2">{t('ingreso.usuario')}</label>
        <input id="usuario" className="campo" value={usuario} onChange={(e) => setUsuario(e.target.value)}
          autoComplete="username" autoCapitalize="none" spellCheck={false} required />

        <label htmlFor="contrasena" className="apagado">{t('ingreso.contrasena')}</label>
        <input id="contrasena" className="campo" type="password" value={contrasena}
          onChange={(e) => setContrasena(e.target.value)} autoComplete="current-password" required />

        <label htmlFor="idioma" className="apagado">{t('ingreso.idioma')}</label>
        <select id="idioma" className="campo" value={idioma}
          onChange={(e) => { setIdioma(e.target.value); cambiarIdioma(e.target.value) }}>
          {IDIOMAS.map((i) => <option key={i.id} value={i.id}>{i.etiqueta}</option>)}
        </select>

        <label className="mt-1 flex min-h-12 cursor-pointer items-center gap-3 font-bold">
          <input type="checkbox" className="h-6 w-6 shrink-0 accent-negro" checked={mantener} onChange={(e) => setMantener(e.target.checked)} />
          {t('ingreso.mantener')}
        </label>

        {cierre && cierre !== 'Salio' && (
          <div className="caja caja-alerta text-sm" role="alert"><b>{t(`ingreso.cierre.${cierre}`)}</b></div>
        )}

        {vencido && (
          <div className="caja caja-alerta text-sm" role="alert">
            <b>{t('ingreso.vencida', { id: vencido === 'fuera' ? '—' : vencido })}</b>
          </div>
        )}

        {tu && (tu.id ? (
          <div className="caja caja-ok text-sm">
            <b>{t('ingreso.turnoDetectado', { id: tu.id, inicio: horaPlanta(tu.inicio), fin: horaPlanta(tu.fin) })}</b>
          </div>
        ) : (
          <div className="caja caja-aviso text-sm"><b>{t('comun.fueraDeTurno')}</b></div>
        ))}

        {error && <div className="caja caja-alerta text-sm" role="alert">{error}</div>}

        <button type="submit" className="btn btn-prim btn-grande mt-1 w-full" disabled={iniciar.isPending}>
          {iniciar.isPending ? t('ingreso.entrando') : t('ingreso.entrar')}
        </button>

        {esNativa ? <Servidor /> : <a className="apagado mt-1 self-center text-sm underline" href="/descargar">{t('ingreso.instalar')}</a>}
      </form>
    </main>
  )
}

// En la app instalada, la dirección del servidor de la planta. Viene puesta al compilar; TI la cambia aquí
// cuando la planta estrena dirección, sin reinstalar.
function Servidor() {
  const { t } = useTranslation()
  const [direccion, setDireccion] = useState(SERVIDOR)
  return (
    <details className="mt-1 text-sm">
      <summary className="apagado cursor-pointer">{t('ingreso.servidor')}: {SERVIDOR.replace(/^https?:\/\//, '') || '—'}</summary>
      <div className="mt-2 flex flex-col gap-2">
        <input className="campo" type="url" inputMode="url" value={direccion} aria-label={t('ingreso.servidor')}
          onChange={(e) => setDireccion(e.target.value)} autoCapitalize="none" spellCheck={false} />
        <button type="button" className="btn w-full" disabled={!/^https:\/\/\S+$/.test(direccion.trim())}
          onClick={() => cambiarServidor(direccion)}>{t('ingreso.servidorUsar')}</button>
        <span className="apagado">{t('ingreso.version', { v: VERSION_APP })}</span>
      </div>
    </details>
  )
}
