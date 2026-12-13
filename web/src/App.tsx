import { App as AppNativa } from '@capacitor/app'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, Route, Routes, useNavigate, useParams, useSearchParams } from 'react-router'
import { api, datos } from '@/api/cliente'
import { useLeerTarjeta } from '@/api/consultas'
import { useTiempoReal, type EstadoConexion } from '@/api/tiempoReal'
import { ProveedorDestello } from '@/componentes/Destello'
import { Cargando, Marco, MensajeError } from '@/componentes/Marco'
import { Administracion } from '@/pantallas/Administracion'
import { Controles } from '@/pantallas/Controles'
import { Demo } from '@/pantallas/Demo'
import { Garantia } from '@/pantallas/Garantia'
import { Inspector } from '@/pantallas/Inspector'
import { Pagador } from '@/pantallas/Pagador'
import { Operario } from '@/pantallas/Operario'
import { Preparador } from '@/pantallas/Preparador'
import { Recuperador } from '@/pantallas/Recuperador'
import { Supervisor } from '@/pantallas/Supervisor'
import { PantallaCambioClave } from '@/sesion/PantallaCambioClave'
import { PantallaDescarga } from '@/sesion/PantallaDescarga'
import { AvisoActualizacion } from '@/nativo/Actualizacion'
import { esNativa } from '@/nativo/plataforma'
import { PantallaIngreso } from '@/sesion/PantallaIngreso'
import { useSesion, type Sesion } from '@/sesion/sesion'
import { guardarLocal, leerLocal } from '@/util/dispositivo'
import { marcarEscaneo } from '@/util/escaneos'
import { ContextoSinRed } from '@/sinred/contexto'
import { useSincronizacion } from '@/sinred/useSincronizacion'

// Cada rol tiene su inicio.
const INICIO_POR_ROL: Record<string, string> = {
  Preparador: '/preparador',
  Operario: '/operario',
  Inspector: '/inspector',
  Recuperador: '/recuperador',
  ControlFinal: '/controles',
  PagadorFinal: '/pagador',
  Supervisor: '/supervisor',
  Garantia: '/garantia',
  Administrador: '/admin',
}

function SinPantallas({ sesion, conexion }: { sesion: Sesion; conexion: EstadoConexion }) {
  const { t } = useTranslation()
  return (
    <Marco sesion={sesion} titulo={t(`roles.${sesion.rol}`)} conexion={conexion} ancho="tableta">
      <div className="caja caja-gris">{t('inicio.sinPantallas')}</div>
    </Marco>
  )
}

// La tarjeta lleva la dirección https://<dominio>/t/T-0457. Al acercarla al celular (NFC) o escanear
// el QR con la cámara del teléfono, se abre aquí. La tarjeta se reutiliza: el enlace no apunta a un carro,
// sino a la tarjeta, y aquí se busca el carro que la lleva ahora. Quien trabaja en el carro deja su lectura;
// supervisor y garantía solo lo miran, sin dejar escaneo. Si llegó por NFC a la app instalada, trae el chip.
function LeerDesdeEnlace({ sesion }: { sesion: Sesion }) {
  const { t } = useTranslation()
  const { tarjeta = '' } = useParams()
  const [busqueda] = useSearchParams()
  const chip = busqueda.get('chip') ?? undefined
  const ir = useNavigate()
  const leer = useLeerTarjeta()
  const [error, setError] = useState<unknown>(null)
  const [libre, setLibre] = useState<string | null>(null)
  const inicio = INICIO_POR_ROL[sesion.rol] ?? '/'
  const hecho = useRef(false)

  useEffect(() => {
    if (hecho.current) return
    hecho.current = true
    const numero = tarjeta.toUpperCase()
    if (sesion.rol === 'Preparador') { ir(`/preparador?tarjeta=${numero}`, { replace: true }); return }
    if (sesion.rol === 'ControlFinal') {
      const puesto = leerLocal('puestoControl')
      ir(`/controles${puesto ? `/${puesto}` : ''}?tarjeta=${numero}`, { replace: true })
      return
    }
    if (sesion.rol === 'Administrador') { ir(inicio, { replace: true }); return }
    if (sesion.rol === 'Supervisor' || sesion.rol === 'Garantia') {
      void api.GET('/api/tarjetas/{numero}', { params: { path: { numero } } }).then((r) => {
        try {
          const info = datos(r)
          if (info.cabina) ir(`${inicio}/carro/${info.cabina}`, { replace: true })
          else setLibre(numero)
        } catch (e) {
          setError(e)
        }
      })
      return
    }
    leer.mutate({ tarjeta: numero, uidNfc: chip }, {
      onSuccess: (c) => {
        marcarEscaneo(c.cabina)
        guardarLocal('ultimoCarro', c.cabina)
        const pantalla = sesion.rol === 'Recuperador' && sesion.base === 'Madc' ? 'ficha' : 'carro'
        ir(`${inicio}/${pantalla}/${c.cabina}`, { replace: true })
      },
    })
  }, [tarjeta, chip, sesion.rol, sesion.base, inicio, ir, leer])

  return (
    <div className="mx-auto flex max-w-[480px] flex-col gap-3 p-4">
      {libre && <div className="caja caja-gris">{t('enlace.libre', { numero: libre })}</div>}
      {leer.error || error || libre
        ? <><MensajeError error={leer.error ?? error} /><button className="btn btn-prim" onClick={() => ir(inicio)}>{t('comun.irAlInicio')}</button></>
        : <Cargando />}
    </div>
  )
}

function Rutas({ sesion }: { sesion: Sesion }) {
  const conexion = useTiempoReal()
  const sinRed = useSincronizacion(sesion.usuario, conexion === 'en-linea')
  const inicio = INICIO_POR_ROL[sesion.rol] ?? '/'
  const pantalla = (() => {
    switch (sesion.rol) {
      case 'Preparador': return <Preparador sesion={sesion} conexion={conexion} />
      case 'Operario': return <Operario sesion={sesion} conexion={conexion} />
      case 'Inspector': return <Inspector sesion={sesion} conexion={conexion} />
      case 'Recuperador': return <Recuperador sesion={sesion} conexion={conexion} />
      case 'ControlFinal': return <Controles sesion={sesion} conexion={conexion} />
      case 'PagadorFinal': return <Pagador sesion={sesion} conexion={conexion} />
      case 'Supervisor': return <Supervisor sesion={sesion} conexion={conexion} />
      case 'Garantia': return <Garantia sesion={sesion} conexion={conexion} />
      case 'Administrador': return <Administracion sesion={sesion} conexion={conexion} />
      default: return <SinPantallas sesion={sesion} conexion={conexion} />
    }
  })()
  return (
    <ContextoSinRed.Provider value={sinRed}>
      <Routes>
        <Route path="/t/:tarjeta" element={<LeerDesdeEnlace sesion={sesion} />} />
        {(sesion.rol === 'Supervisor' || sesion.rol === 'Administrador') && (
          <Route path="/demo" element={<Demo sesion={sesion} conexion={conexion} />} />
        )}
        <Route path={`${inicio}/*`} element={pantalla} />
        <Route path="*" element={<Navigate to={inicio} replace />} />
      </Routes>
    </ContextoSinRed.Provider>
  )
}

// En la app instalada, acercar la tarjeta (NFC) en cualquier pantalla o leer su QR con la cámara del teléfono
// abre la app en /t/T-0457, con la sesión de la app, en lugar del navegador. Sin sesión, pide entrar y después sigue.
function EnlacesDeLaApp() {
  const ir = useNavigate()
  useEffect(() => {
    if (!esNativa) return
    const oyente = AppNativa.addListener('appUrlOpen', ({ url }) => {
      const enlace = new URL(url)
      if (enlace.pathname.startsWith('/t/')) ir(`${enlace.pathname}${enlace.search}`)
    })
    return () => { void oyente.then((o) => o.remove()) }
  }, [ir])
  return null
}

export default function App() {
  // La página de instalar la app es pública: se abre sin sesión, desde un enlace o un QR en la planta.
  if (location.pathname === '/descargar') return <PantallaDescarga />
  return <><AvisoActualizacion /><EnlacesDeLaApp /><AppConSesion /></>
}

function AppConSesion() {
  const sesion = useSesion()
  if (sesion.isPending) return null
  if (!sesion.data) return <PantallaIngreso />
  if (sesion.data.debeCambiarClave) return <PantallaCambioClave sesion={sesion.data} />
  return (
    <ProveedorDestello>
      <Rutas sesion={sesion.data} />
    </ProveedorDestello>
  )
}
