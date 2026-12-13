import createClient, { type Middleware } from 'openapi-fetch'
import { textoDe, type MensajeApi } from '@/i18n/textos'
import { CREDENCIALES, SERVIDOR } from '@/nativo/plataforma'
import type { paths } from './esquema'

// Error con el formato ProblemDetails de la API. Si trae código, se muestra en el idioma de la persona;
// si no, el texto en español del servidor.
export class ErrorApi extends Error {
  readonly estado: number
  readonly detalle: string
  readonly mensaje?: MensajeApi

  constructor(estado: number, detalle: string, mensaje?: MensajeApi) {
    super(detalle)
    this.estado = estado
    this.detalle = detalle
    this.mensaje = mensaje
  }

  get texto(): string {
    return textoDe(this.mensaje) || this.detalle
  }
}

const cabeceraPropia: Middleware = {
  onRequest({ request }) {
    request.headers.set('X-Etiqueta', '1')
    return request
  },
}

export const api = createClient<paths>({ baseUrl: SERVIDOR, credentials: CREDENCIALES })
api.use(cabeceraPropia)

export interface Problema { title?: string; detail?: string; status?: number; codigo?: string; datos?: Record<string, string> }

export function errorDe(estado: number, p: Problema): ErrorApi {
  const detalle = p.detail ?? p.title ?? `Error ${estado}`
  return new ErrorApi(estado, detalle, p.codigo ? { codigo: p.codigo, texto: detalle, datos: p.datos } : undefined)
}

// Convierte la respuesta de openapi-fetch en datos o en ErrorApi.
export function datos<T>(r: { data?: T; error?: unknown; response: Response }): T {
  if (r.response.ok && r.data !== undefined) return r.data
  if (r.response.ok && r.response.status === 204) return undefined as T
  throw errorDe(r.response.status, (r.error ?? {}) as Problema)
}
