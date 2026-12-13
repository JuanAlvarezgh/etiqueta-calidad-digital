import { Moon, Sun } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useTema } from '@/util/tema'

// Botón para pasar de «señal clara» a «noche de línea» y volver. Muestra a qué tema lleva, no en cuál está.
export function SelectorTema({ className = '' }: { className?: string }) {
  const { t } = useTranslation()
  const [tema, cambiar] = useTema()
  const otro = tema === 'noche' ? 'clara' : 'noche'
  const Icono = otro === 'noche' ? Moon : Sun
  return (
    <button type="button" className={`btn min-h-12 px-2.5 py-1.5 text-sm ${className}`} onClick={() => cambiar(otro)}
      aria-label={t(`tema.pasarA.${otro}`)} title={t(`tema.pasarA.${otro}`)}>
      <Icono size={17} aria-hidden />
    </button>
  )
}
