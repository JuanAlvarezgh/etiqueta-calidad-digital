import { Check, ListChecks, ScanLine } from 'lucide-react'
import { useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Route, Routes, useNavigate, useParams } from 'react-router'
import { useAccionDefecto, useCarro, useColaRecuperacion, useLeerTarjeta, type BaseLinea, type Defecto } from '@/api/consultas'
import type { EstadoConexion } from '@/api/tiempoReal'
import { instruccionDe, instruccionDePieza } from '@/catalogo'
import { Chip, ChipEstado, Descripcion, Sellos, TarjetaCarro } from '@/componentes/Carro'
import { nombreBase, nombreDefecto } from '@/componentes/formato'
import { Deshacer } from '@/componentes/Destello'
import { useDestello } from '@/componentes/destelloContexto'
import { Cargando, Marco, MensajeError, type ItemNav } from '@/componentes/Marco'
import { Escaner } from '@/escaneo/Escaner'
import { useAbrirCarro } from '@/escaneo/useAbrirCarro'
import { tc } from '@/i18n/textos'
import { pendienteDe, useSinRed } from '@/sinred/contexto'
import { GuardadoLocal } from '@/sinred/envio'
import { FichaMadc } from './FichaMadc'
import type { Sesion } from '@/sesion/sesion'
import { escaneadoHace, marcarEscaneo } from '@/util/escaneos'
import { horaPlanta } from '@/util/hora'

// Recuperador de la base: retrabaja el defecto y pone su sello redondo (el código de su puesto).
// Con su sello el defecto no se cierra: falta la validación del inspector.
export function Recuperador({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  const base = (sesion.base ?? 'Soldadura') as BaseLinea
  const nav: ItemNav[] = [
    { a: '/recuperador', texto: t('nav.cola'), icono: ListChecks, fin: true },
    { a: '/recuperador/escanear', texto: t('nav.escanear'), icono: ScanLine },
  ]
  const madc = base === 'Madc'
  return (
    <Marco sesion={sesion} titulo={t('recuperador.titulo', { base: nombreBase(base) })} conexion={conexion} nav={madc ? undefined : nav} ancho={madc ? 'tableta' : 'celular'}>
      <Routes>
        <Route index element={<Cola base={base} puesto={sesion.puesto} />} />
        <Route path="ficha/:cabina" element={<FichaMadc />} />
        <Route path="escanear" element={<Escanear />} />
        <Route path="carro/:cabina" element={<CarroRecuperador sesion={sesion} />} />
      </Routes>
    </Marco>
  )
}

function Cola({ base, puesto }: { base: BaseLinea; puesto?: string | null }) {
  const { t } = useTranslation()
  const ir = useNavigate()
  const cola = useColaRecuperacion(base)
  return (
    <>
      <h1 className="titulo">{t('recuperador.cola')}</h1>
      <p className="apagado -mt-2">{puesto ? `${t('recuperador.puesto', { puesto })} ` : ''}{t('recuperador.orden', { base: nombreBase(base) })}</p>
      {base === 'Madc' && <div className="caja caja-gris text-sm">{t('recuperador.madcFicha')}</div>}
      <div className="flex flex-col border-t border-g300">
        {cola.isPending && <Cargando />}
        {cola.data?.length === 0 && <div className="apagado py-3">{t('recuperador.sinPendientes')}</div>}
        {cola.data?.map((c, i) => (
          <button key={c.cabina} className="flex min-h-14 items-center gap-3 border-b border-g300 px-1 py-3 text-left hover:bg-g100"
            onClick={() => ir(base === 'Madc' ? `/recuperador/ficha/${c.cabina}` : `/recuperador/carro/${c.cabina}`)}>
            <div className="min-w-0 flex-1">
              <b className="block text-[15px]">{t('carro.cabina', { cabina: c.cabina })}</b>
              <span className="block truncate text-[13px] text-g600">{t('recuperador.porRecuperar', { count: c.pendientes })} · {c.problemas.map(tc).join(' · ')}</span>
            </div>
            {i === 0 && <Chip tono="rojo">{t('recuperador.primero')}</Chip>}
          </button>
        ))}
      </div>
    </>
  )
}

function Escanear() {
  const { t } = useTranslation()
  const ir = useNavigate()
  const { abrir, leer } = useAbrirCarro((cabina) => `/recuperador/carro/${cabina}`)
  return (
    <>
      <Escaner ocupado={leer.isPending} alLeer={abrir} />
      <MensajeError error={leer.error} />
      <button className="btn w-full" onClick={() => ir('/recuperador')}>{t('comun.cancelar')}</button>
    </>
  )
}

function CarroRecuperador({ sesion }: { sesion: Sesion }) {
  const { t } = useTranslation()
  const { cabina = '' } = useParams()
  const ir = useNavigate()
  const carro = useCarro(cabina)
  const leer = useLeerTarjeta()
  const accion = useAccionDefecto()
  const destello = useDestello()
  const [escaneando, setEscaneando] = useState(false)
  const [sellados, setSellados] = useState<Record<string, number>>({})
  const { pendientes } = useSinRed()
  if (carro.isPending) return <Cargando />
  if (!carro.data) return <MensajeError error={carro.error} />

  const c = carro.data
  // Contra los cierres en lote: solo se sella con el carro escaneado hace menos de 30 minutos.
  const escaneado = escaneadoHace(cabina)
  const defs = c.defectos.filter((d) => d.estado === 'Pendiente' || d.estado === 'Recuperado')
  const sello = sesion.puesto ?? sesion.iniciales

  const sellar = (d: Defecto) => accion.mutate({ id: d.id, accion: 'recuperar', cabina, descripcion: nombreDefecto(d) }, {
    onSuccess: () => {
      destello.mostrar(t('recuperador.sellado', { sello }), t('recuperador.faltaValidar', { defecto: nombreDefecto(d) }))
      setSellados((s) => ({ ...s, [d.id]: Date.now() + 60_000 }))
    },
    onError: (e) => { if (e instanceof GuardadoLocal) destello.mostrar(t('recuperador.selladoSinRed', { sello }), t('comun.seEnviaAlVolver', { que: nombreDefecto(d) })) },
  })

  return (
    <>
      <button className="btn min-h-12 self-start px-3 py-1.5" onClick={() => ir('/recuperador')}>‹ {t('nav.cola')}</button>
      <TarjetaCarro carro={c} />
      {!escaneado && (escaneando ? (
        <>
          <Escaner ocupado={leer.isPending} alLeer={(tarjeta, uidNfc) => leer.mutate({ tarjeta, uidNfc, cabina: tarjeta === c.tarjeta ? cabina : undefined }, {
            onSuccess: (leido) => {
              if (leido.cabina !== cabina) { ir(`/recuperador/carro/${leido.cabina}`); return }
              marcarEscaneo(cabina)
              setEscaneando(false)
            },
            // Sin red: si es la tarjeta de este carro, el escaneo queda en la cola y ya se puede sellar.
            onError: (e) => { if (e instanceof GuardadoLocal && tarjeta === c.tarjeta) { marcarEscaneo(cabina); setEscaneando(false) } },
          })} />
          <MensajeError error={leer.error} />
        </>
      ) : (
        <div className="caja caja-aviso">
          <Trans t={t} i18nKey="recuperador.escaneeAntes" values={{ cabina }} components={{ b: <b /> }} />
          <button className="btn btn-prim mt-2.5 w-full" onClick={() => setEscaneando(true)}><ScanLine aria-hidden /> {t('comun.escanearTarjeta')}</button>
        </div>
      ))}

      {/* Si el carro está en otra base, se dice dónde está: «no tiene defectos» confundía al recuperador. */}
      {defs.length === 0 && (sesion.base && c.baseActual && c.baseActual !== sesion.base
        ? <div className="caja caja-aviso">{t('linea.carroEnOtraBase', { base: nombreBase(c.baseActual), mia: nombreBase(sesion.base as BaseLinea) })}</div>
        : <div className="caja caja-ok">{t('recuperador.sinDefectos')}</div>)}
      {defs.map((d) => {
        const instruccion = d.sistema ? instruccionDe(d.sistema) : d.base ? instruccionDePieza(d.base) : undefined
        return (
          <div key={d.id} className={`caja ${d.estado === 'Recuperado' ? 'caja-gris' : ''}`}>
            <div className="flex items-center justify-between gap-2">
              <b>{nombreDefecto(d)}</b>
              <span className="flex items-center gap-1.5"><Sellos recuperacion={d.selloRecuperacion} /><ChipEstado estado={d.estado} /></span>
            </div>
            <Descripcion texto={d.descripcion} />
            {pendienteDe(pendientes, d.id) ? (
              <div className="mt-2"><Chip tono="ambar">{t('comun.sinEnviar', { accion: t('recuperador.selladoCorto') })}</Chip></div>
            ) : d.estado === 'Pendiente' ? (
              <>
                {instruccion && <div className="apagado my-2">{t('recuperador.controlar', { instruccion: tc(instruccion) })}</div>}
                <button className="btn btn-prim w-full" disabled={!escaneado || accion.isPending} aria-busy={accion.isPending} onClick={() => sellar(d)}>
                  <Check aria-hidden /> {t('recuperador.ponerSello')}
                </button>
              </>
            ) : (
              <>
                <div className="apagado mt-1.5">{t('recuperador.selladoPor', { nombre: d.recuperadoPor, hora: horaPlanta(d.historial.at(-1)?.hora) })}</div>
                {sellados[d.id] && (
                  <div className="mt-2"><Deshacer hasta={sellados[d.id]} ocupado={accion.isPending}
                    alDeshacer={() => accion.mutate({ id: d.id, accion: 'deshacer' }, { onSuccess: () => setSellados((s) => Object.fromEntries(Object.entries(s).filter(([k]) => k !== d.id))) })} /></div>
                )}
              </>
            )}
          </div>
        )
      })}
      <MensajeError error={accion.error} />
    </>
  )
}
