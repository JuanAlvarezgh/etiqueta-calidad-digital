import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, datos } from '@/api/cliente'
import type { components } from '@/api/esquema'
import { cambiarIdioma } from '@/i18n'
import { establecerUsuario } from '@/sinred/cola'
import { sincronizar } from '@/sinred/envio'
import { guardarLocal, idDispositivo, leerLocal } from '@/util/dispositivo'

export type Sesion = components['schemas']['SesionDto']
export type Turno = components['schemas']['TurnoDto']

const CLAVE = ['sesion'] as const

// Turno con el que se abrió la última sesión; sirve para decir «su sesión del turno mañana terminó».
let turnoDeLaSesion: string | null = null
let sesionVencida: string | null = null
// Por qué administración cerró la sesión de este dispositivo (llega por el tiempo real).
let cierreRemoto: string | null = null

export function turnoVencido(): string | null {
  return sesionVencida
}

export function cierreDeSesion(): string | null {
  return cierreRemoto
}

export function marcarCierreRemoto(cierre: string) {
  cierreRemoto = cierre
  sesionVencida = null
  turnoDeLaSesion = null
}

async function consultar(): Promise<Sesion | null> {
  const r = await api.GET('/api/sesion')
  if (r.response.status === 401) {
    if (turnoDeLaSesion && !cierreRemoto) sesionVencida = turnoDeLaSesion
    turnoDeLaSesion = null
    establecerUsuario(null)
    return null
  }
  const s = datos(r)
  turnoDeLaSesion = s.turno.id ?? 'fuera'
  cambiarIdioma(s.idioma)
  establecerUsuario(s.usuario)
  return s
}

export function useSesion() {
  return useQuery({ queryKey: CLAVE, queryFn: consultar, staleTime: 60_000, retry: false })
}

export function useTurno() {
  return useQuery({
    queryKey: ['turno'],
    queryFn: async () => datos(await api.GET('/api/turno')),
    refetchInterval: 30_000,
  })
}

export function ultimoUsuario(): string {
  return leerLocal('ultimoUsuario') ?? ''
}

export function useIniciarSesion() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async (p: { usuario: string; contrasena: string; idioma: string; mantener: boolean }) =>
      datos(await api.POST('/api/sesion', { body: { ...p, dispositivo: idDispositivo() } })),
    onSuccess: (s) => {
      sesionVencida = null
      cierreRemoto = null
      turnoDeLaSesion = s.turno.id ?? 'fuera'
      guardarLocal('ultimoUsuario', s.usuario)
      cambiarIdioma(s.idioma)
      establecerUsuario(s.usuario)
      cliente.setQueryData(CLAVE, s)
      // Si quedó algo guardado sin red de un turno anterior de esta misma persona, se envía ahora.
      void sincronizar()
    },
  })
}

// La contraseña temporal de administración se cambia antes de trabajar.
export function useCambiarClave() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async (p: { actual: string; nueva: string }) => datos(await api.POST('/api/sesion/clave', { body: p })),
    onSuccess: (s) => cliente.setQueryData(CLAVE, s),
  })
}

export function useCerrarSesion() {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: async () => { await api.DELETE('/api/sesion') },
    onSettled: () => {
      turnoDeLaSesion = null
      establecerUsuario(null)
      cliente.setQueryData(CLAVE, null)
    },
  })
}
