import { useQuery } from '@tanstack/react-query'
import i18n from '@/i18n'
import { guardarLocal, leerLocal } from '@/util/dispositivo'
import { api, datos } from './cliente'
import type { components } from './esquema'

export type ListaCatalogo = components['schemas']['ListaCatalogo']
type Listas = components['schemas']['ListaCatalogoDto'][]

// Las listas que define calidad (problemas, anomalías, planes de vigilancia…). Se guardan en el dispositivo:
// si se cae la red, la pantalla sigue ofreciendo los mismos valores.
const CLAVE_LOCAL = 'catalogos'

function leerGuardadas(): Listas | undefined {
  try {
    const texto = leerLocal(CLAVE_LOCAL)
    return texto ? (JSON.parse(texto) as Listas) : undefined
  } catch {
    return undefined
  }
}

// Cada valor trae sus traducciones: se suman al catálogo de la app para que tc() los muestre en el idioma de la persona.
function cargarTraducciones(listas: Listas) {
  for (const idioma of ['pt', 'en', 'ko', 'fr'] as const) {
    const textos: Record<string, string> = {}
    for (const l of listas) for (const v of l.valores) if (v[idioma]) textos[v.texto] = v[idioma]!
    i18n.addResourceBundle(idioma, 'cat', textos, true, true)
  }
}

const guardadas = leerGuardadas()
if (guardadas) cargarTraducciones(guardadas)

export function useCatalogos() {
  return useQuery({
    queryKey: ['catalogos'],
    queryFn: async () => {
      const listas = datos(await api.GET('/api/catalogos'))
      cargarTraducciones(listas)
      guardarLocal(CLAVE_LOCAL, JSON.stringify(listas))
      return listas
    },
    initialData: guardadas,
    initialDataUpdatedAt: 0,
    staleTime: 5 * 60_000,
  })
}

// Los textos en español de una lista, en el orden de calidad. Es lo que se guarda en la historia del carro.
export function useLista(lista: ListaCatalogo | undefined): string[] {
  const c = useCatalogos()
  return c.data?.find((l) => l.lista === lista)?.valores.map((v) => v.texto) ?? []
}

export const LISTA_PROBLEMAS: Record<'Soldadura' | 'Pintura' | 'Ensamble' | 'Madc', ListaCatalogo> = {
  Soldadura: 'ProblemasSoldadura', Pintura: 'ProblemasPintura', Ensamble: 'ProblemasEnsamble', Madc: 'ProblemasMadc',
}
