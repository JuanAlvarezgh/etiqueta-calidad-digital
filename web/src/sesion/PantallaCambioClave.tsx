import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { MensajeError } from '@/componentes/Marco'
import { Marca } from '@/componentes/Marca'
import { useCambiarClave, useCerrarSesion, type Sesion } from './sesion'

// La primera entrada con la contraseña temporal que dio administración: antes de trabajar se pone una propia.
// Lo que se firma en la línea tiene que ser de esta persona y de nadie más.
export function PantallaCambioClave({ sesion }: { sesion: Sesion }) {
  const { t } = useTranslation()
  const cambiar = useCambiarClave()
  const salir = useCerrarSesion()
  const [actual, setActual] = useState('')
  const [nueva, setNueva] = useState('')
  const [repetida, setRepetida] = useState('')
  const distintas = repetida.length > 0 && nueva !== repetida

  const enviar = (e: FormEvent) => {
    e.preventDefault()
    if (nueva !== repetida) return
    cambiar.mutate({ actual, nueva }, { onError: () => { setNueva(''); setRepetida('') } })
  }

  return (
    <main className="flex min-h-full items-center justify-center bg-blanco p-4">
      <form onSubmit={enviar} className="flex w-full max-w-[420px] flex-col gap-2.5 border border-g300 bg-blanco p-6">
        <Marca className="mb-1.5 h-11 w-auto aspect-[2/3] self-start" />
        <h1 className="titulo">{t('clave.titulo')}</h1>
        <p className="apagado">{t('clave.explicacion', { nombre: sesion.nombre })}</p>

        <label htmlFor="clave-actual" className="apagado mt-2">{t('clave.actual')}</label>
        <input id="clave-actual" className="campo" type="password" autoComplete="current-password" value={actual} onChange={(e) => setActual(e.target.value)} required />

        <label htmlFor="clave-nueva" className="apagado">{t('clave.nueva')}</label>
        <input id="clave-nueva" className="campo" type="password" autoComplete="new-password" value={nueva} onChange={(e) => setNueva(e.target.value)} required />
        <p className="apagado -mt-1 text-sm">{t('clave.reglas')}</p>

        <label htmlFor="clave-repetida" className="apagado">{t('clave.repetida')}</label>
        <input id="clave-repetida" className="campo" type="password" autoComplete="new-password" value={repetida} onChange={(e) => setRepetida(e.target.value)}
          aria-invalid={distintas} required />
        {distintas && <div className="text-sm text-rojo">{t('clave.noCoinciden')}</div>}

        <MensajeError error={cambiar.error} />
        <button type="submit" className="btn btn-prim btn-grande mt-1 w-full" disabled={cambiar.isPending || distintas || !nueva}>
          {t('clave.guardar')}
        </button>
        <button type="button" className="btn w-full" onClick={() => salir.mutate()}>{t('comun.salir')}</button>
      </form>
    </main>
  )
}
