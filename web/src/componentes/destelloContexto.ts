import { createContext, useContext } from 'react'

interface ContextoDestello { mostrar: (titulo: string, detalle?: string, ms?: number) => void }

export const Contexto = createContext<ContextoDestello>({ mostrar: () => {} })

export const useDestello = () => useContext(Contexto)
