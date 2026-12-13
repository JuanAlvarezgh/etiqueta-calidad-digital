import { useCallback, useState, type ReactNode } from 'react'

export interface PedidoSeguro {
  detalle: ReactNode
  boton: string
  peligro?: boolean
  accion: () => void
}

// Celular: pantalla táctil y angosta. Una tableta o un PC con pantalla táctil no piden la confirmación.
const esCelular = () => window.matchMedia('(pointer: coarse) and (max-width: 767px)').matches

// pedir(...) ejecuta la acción en el PC y, en el celular, la deja pendiente de confirmar en <HojaSeguro>.
export function useSeguro() {
  const [pedido, setPedido] = useState<PedidoSeguro | null>(null)
  const cerrar = useCallback(() => setPedido(null), [])
  const pedir = (p: PedidoSeguro) => { if (esCelular()) setPedido(p); else p.accion() }
  return { pedir, pedido, cerrar }
}
