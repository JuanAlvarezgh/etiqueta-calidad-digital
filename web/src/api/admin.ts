import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { v7 as uuidv7 } from 'uuid'
import type { ListaCatalogo } from './catalogos'
import { api, datos } from './cliente'
import type { components } from './esquema'

type E = components['schemas']
export type UsuarioAdmin = E['UsuarioAdminDto']
export type ClaveTemporal = E['ClaveTemporalDto']
export type SesionAdmin = E['SesionAdminDto']
export type ValorAdmin = E['ValorAdminDto']
export type Rol = E['Rol']
export type BaseLinea = NonNullable<E['BaseLinea']>

// Administración trabaja siempre en línea: estos cambios no pasan por la cola del dispositivo.
const evento = () => ({ eventoId: uuidv7() })

export function useUsuariosAdmin() {
  return useQuery({ queryKey: ['admin', 'usuarios'], queryFn: async () => datos(await api.GET('/api/admin/usuarios')) })
}

export function useSesionesAdmin() {
  return useQuery({ queryKey: ['admin', 'sesiones'], queryFn: async () => datos(await api.GET('/api/admin/sesiones')), refetchInterval: 30_000 })
}

export function useCatalogosAdmin() {
  return useQuery({ queryKey: ['admin', 'catalogos'], queryFn: async () => datos(await api.GET('/api/admin/catalogos')) })
}

function useCambio<A, R>(hacer: (a: A) => Promise<R>, refrescar: string[][]) {
  const cliente = useQueryClient()
  return useMutation({
    mutationFn: hacer,
    onSuccess: () => { for (const clave of refrescar) void cliente.invalidateQueries({ queryKey: clave }) },
  })
}

const PERSONAS = [['admin', 'usuarios'], ['admin', 'sesiones']]

export interface DatosNuevaPersona { usuario: string; nombre: string; iniciales: string; rol: Rol; base: BaseLinea | null; puesto: string | null; idioma: string }
export interface DatosPersona { nombre: string; base: BaseLinea | null; puesto: string | null; idioma: string }

export const useCrearUsuario = () => useCambio(async (p: DatosNuevaPersona) =>
  datos(await api.POST('/api/admin/usuarios', { body: { ...evento(), ...p } })), PERSONAS)

export const useEditarUsuario = () => useCambio(async ({ usuario, ...p }: DatosPersona & { usuario: string }) =>
  datos(await api.PUT('/api/admin/usuarios/{usuario}', { params: { path: { usuario } }, body: { ...evento(), ...p } })), PERSONAS)

export const useDesactivarUsuario = () => useCambio(async (usuario: string) =>
  datos(await api.POST('/api/admin/usuarios/{usuario}/desactivar', { params: { path: { usuario } }, body: evento() })), PERSONAS)

export const useActivarUsuario = () => useCambio(async (usuario: string) =>
  datos(await api.POST('/api/admin/usuarios/{usuario}/activar', { params: { path: { usuario } }, body: evento() })), PERSONAS)

export const useRestablecerClave = () => useCambio(async (usuario: string) =>
  datos(await api.POST('/api/admin/usuarios/{usuario}/restablecer-clave', { params: { path: { usuario } }, body: evento() })), PERSONAS)

export const useCerrarSesionesDe = () => useCambio(async (usuario: string) =>
  datos(await api.POST('/api/admin/usuarios/{usuario}/cerrar-sesiones', { params: { path: { usuario } }, body: evento() })), PERSONAS)

export const useCerrarSesion = () => useCambio(async (id: string) =>
  datos(await api.POST('/api/admin/sesiones/{id}/cerrar', { params: { path: { id } }, body: evento() })), PERSONAS)

const LISTAS = [['admin', 'catalogos'], ['catalogos'], ['reglas']]

export interface Traducciones { pt: string | null; en: string | null; ko: string | null; fr: string | null }

export const useCrearValor = () => useCambio(async ({ lista, ...p }: Traducciones & { lista: ListaCatalogo; texto: string }) =>
  datos(await api.POST('/api/admin/catalogos/{lista}', { params: { path: { lista } }, body: { ...evento(), ...p } })), LISTAS)

export const useEditarValor = () => useCambio(async ({ id, ...p }: Traducciones & { id: string; activo: boolean }) =>
  datos(await api.PUT('/api/admin/catalogos/valores/{id}', { params: { path: { id } }, body: { ...evento(), ...p } })), LISTAS)

export const useOrdenarLista = () => useCambio(async ({ lista, ids }: { lista: ListaCatalogo; ids: string[] }) =>
  datos(await api.PUT('/api/admin/catalogos/{lista}/orden', { params: { path: { lista } }, body: { ...evento(), ids } })), LISTAS)

export type ChipRegistrado = E['ChipRegistradoDto']

// Tarjetas cuyo chip ya quedó registrado al programarlas.
export function useTarjetasConChip() {
  return useQuery({ queryKey: ['admin', 'tarjetas'], queryFn: async () => datos(await api.GET('/api/admin/tarjetas')) })
}

export const useRegistrarChip = () => useCambio(async ({ numero, chip }: { numero: string; chip: string }) =>
  datos(await api.POST('/api/admin/tarjetas/{numero}/chip', { params: { path: { numero } }, body: { ...evento(), chip } })), [['admin', 'tarjetas']])
