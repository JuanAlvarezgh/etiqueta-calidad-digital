import { Haptics, NotificationType } from '@capacitor/haptics'
import { esNativa } from './plataforma'

// En la planta hay ruido y se trabaja con guantes: además del destello verde, el celular vibra.
// Una vibración corta confirma; una doble avisa que algo no se pudo hacer.
export function vibrarConfirmacion() {
  if (esNativa) void Haptics.notification({ type: NotificationType.Success }).catch(() => undefined)
  else navigator.vibrate?.(40)
}

export function vibrarError() {
  if (esNativa) void Haptics.notification({ type: NotificationType.Error }).catch(() => undefined)
  else navigator.vibrate?.([60, 60, 60])
}
