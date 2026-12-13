import { numero } from '@/i18n/textos'

// Números para leer de lejos: enteros tal cual y un decimal con la coma o el punto del idioma de la persona.
export const formato = (v: number) => numero(v, 1)
