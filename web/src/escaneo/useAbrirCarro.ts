import { useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { useLeerTarjeta, type Carro } from '@/api/consultas'
import { GuardadoLocal } from '@/sinred/envio'
import { guardarLocal } from '@/util/dispositivo'
import { marcarEscaneo } from '@/util/escaneos'

// El carro que este dispositivo ya abrió alguna vez, por el número de su tarjeta.
export function carroEnCache(cliente: ReturnType<typeof useQueryClient>, tarjeta: string): Carro | undefined {
  return cliente.getQueriesData<Carro>({ queryKey: ['carro'] }).map(([, c]) => c).find((c) => c?.tarjeta === tarjeta)
}

// Escanear y abrir el carro. Sin red, el escaneo queda en la cola y, si el carro ya se había abierto en este
// dispositivo, se abre con lo que se tiene; un carro nuevo no se puede abrir sin red (no hay sus datos).
export function useAbrirCarro(ruta: (cabina: string) => string) {
  const leer = useLeerTarjeta()
  const ir = useNavigate()
  const cliente = useQueryClient()
  const entrar = (cabina: string) => {
    marcarEscaneo(cabina)
    guardarLocal('ultimoCarro', cabina)
    ir(ruta(cabina))
  }
  const abrir = (tarjeta: string, uidNfc?: string) => {
    const conocido = carroEnCache(cliente, tarjeta)
    leer.mutate({ tarjeta, uidNfc, cabina: conocido?.cabina }, {
      onSuccess: (c) => entrar(c.cabina),
      onError: (e) => { if (e instanceof GuardadoLocal && conocido) entrar(conocido.cabina) },
    })
  }
  return { abrir, leer }
}
