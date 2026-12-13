import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { ErrorApi } from '@/api/cliente'
import App from './App'
import { arrancarNativa } from './nativo/arranque'
import { esNativa } from './nativo/plataforma'
import { aplicarTemaGuardado } from './util/tema'
import './i18n'
import './index.css'

aplicarTemaGuardado()

// Un 401 en cualquier consulta significa que la sesión venció: se vuelve a pedir la sesión,
// lo que lleva a la pantalla de entrada con el aviso.
const al401 = (error: unknown) => {
  if (error instanceof ErrorApi && error.estado === 401) void cliente.invalidateQueries({ queryKey: ['sesion'] })
}

const cliente: QueryClient = new QueryClient({
  queryCache: new QueryCache({ onError: al401 }),
  mutationCache: new MutationCache({ onError: al401 }),
  defaultOptions: {
    queries: { refetchOnWindowFocus: true },
    // Sin red, TanStack pausaría la acción hasta que vuelva. Aquí no debe esperar: «enviar» la guarda
    // en la cola del dispositivo y la persona sigue trabajando.
    mutations: { networkMode: 'always' },
  },
})

// En la web, el service worker deja la app lista para trabajar sin red. En la app instalada la interfaz ya
// viene dentro del celular: no hace falta, y no debe guardar una versión vieja después de actualizarla.
if (!esNativa) void import('virtual:pwa-register').then(({ registerSW }) => registerSW({ immediate: true }))
arrancarNativa()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={cliente}>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
)
