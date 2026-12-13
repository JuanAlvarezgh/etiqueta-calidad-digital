import { Capacitor } from '@capacitor/core'
import { guardarLocal, leerLocal } from '@/util/dispositivo'

// ¿Corre como app instalada (Android o iPhone) o como página web?
export const esNativa = Capacitor.isNativePlatform()
export const sistema = Capacitor.getPlatform() as 'android' | 'ios' | 'web'

// En la web, la interfaz y el servidor son la misma dirección. En la app nativa, la interfaz viaja dentro
// del celular y habla con el servidor de la planta: el de esta compilación o el que configure TI.
const guardado = esNativa ? leerLocal('servidor') : null
export const SERVIDOR: string = esNativa ? (guardado ?? import.meta.env.VITE_SERVIDOR ?? '') : ''

export const url = (ruta: string) => `${SERVIDOR}${ruta}`

// Desde la app la cookie de sesión viaja a otro origen: hay que pedir que la incluya.
export const CREDENCIALES: RequestCredentials = esNativa ? 'include' : 'same-origin'

export function cambiarServidor(direccion: string) {
  guardarLocal('servidor', direccion.trim().replace(/\/+$/, ''))
  location.reload()
}

// La dirección que un celular puede abrir. En el PC de desarrollo la página corre en localhost, que el celular
// no alcanza: ahí se usa la dirección pública con la que se compiló (el túnel o el dominio).
export function direccionPublica(): string {
  if (esNativa) return SERVIDOR
  const local = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname)
  return (local && import.meta.env.VITE_SERVIDOR) || location.origin
}
