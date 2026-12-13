import { Lightbulb } from 'lucide-react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { usePerfilCarro, type Carro, type EstadoDefecto } from '@/api/consultas'
import { nombreDefecto, nombreLote } from '@/componentes/formato'
import { numero, tc } from '@/i18n/textos'

// Cabina en grande: es lo que el operario compara con el carro que tiene enfrente.
// Debajo, el lote del secuencial: «AOM 247 · 2 de 4 · KWID MY26 6A · MEX».
export function TarjetaCarro({ carro, extra }: { carro: Pick<Carro, 'cabina' | 'modelo' | 'color' | 'tarjeta'> & Partial<Pick<Carro, 'lote'>>; extra?: ReactNode }) {
  const { t } = useTranslation()
  return (
    <div className="flex items-center gap-3.5 border border-negro px-3.5 py-3">
      <div>
        <div className="codigo text-[30px] leading-none font-extrabold">{carro.cabina}</div>
        <div className="text-[13px] leading-snug text-g600">
          {tc(carro.modelo)} · {tc(carro.color)}<br />{carro.tarjeta ? <span className="codigo">{t('carro.tarjeta', { tarjeta: carro.tarjeta })}</span> : t('carro.sinTarjeta')}
          {carro.lote && <><br /><b className="text-negro">{nombreLote(carro.lote)} · {carro.lote.version} · {carro.lote.destino}</b></>}
        </div>
      </div>
      {extra && <div className="ml-auto text-right">{extra}</div>}
    </div>
  )
}

// Un color, un significado, y siempre con texto: rojo pendiente, ámbar por confirmar, azul por validar, verde validado.
const COLORES: Record<EstadoDefecto, string> = {
  Reportado: 'text-ambar',
  Pendiente: 'text-rojo',
  Recuperado: 'text-azul',
  Validado: 'text-verde',
  Anulado: 'text-g600',
}

export function ChipEstado({ estado }: { estado: EstadoDefecto }) {
  const { t } = useTranslation()
  return <span className={`chip ${COLORES[estado]}`}>{t(`estados.${estado}`)}</span>
}

export function Chip({ tono, children }: { tono: 'rojo' | 'verde' | 'ambar' | 'azul' | 'neutro' | 'lleno'; children: ReactNode }) {
  const clase = { rojo: 'text-rojo', verde: 'text-verde', ambar: 'text-ambar', azul: 'text-azul', neutro: 'text-g600', lleno: 'bg-negro text-blanco border-negro' }[tono]
  return <span className={`chip ${clase}`}>{children}</span>
}

// Los dos sellos de la hoja, ahora digitales: redondo del recuperador (puesto) y cuadrado del inspector (OK + iniciales).
export function Sellos({ recuperacion, validacion }: { recuperacion?: string | null; validacion?: string | null }) {
  const { t } = useTranslation()
  if (!recuperacion && !validacion) return null
  return (
    <span className="inline-flex shrink-0 items-center gap-1.5">
      {recuperacion && (
        <span title={t('carro.selloRecuperador')} className="grid h-10 w-10 place-items-center rounded-full border-2 codigo border-negro bg-blanco text-center text-[10px] leading-none font-extrabold text-negro">
          {recuperacion}
        </span>
      )}
      {validacion && (
        <span title={t('carro.selloInspector')} className="border-2 codigo border-negro bg-blanco px-1.5 py-1 text-[11px] leading-none font-extrabold whitespace-nowrap text-negro">
          {validacion}
        </span>
      )}
    </span>
  )
}

// Lo que la persona escribió al reportar, tal cual, entre comillas.
export function Descripcion({ texto }: { texto?: string | null }) {
  if (!texto) return null
  return <span className="block text-[13px] text-g900 italic">«{texto}»</span>
}

export const LARGO_DESCRIPCION = 300

// Campo opcional al reportar: lo que no cabe en la lista de problemas («rayón de 3 cm cerca de la manija»).
export function CampoDescripcion({ valor, alCambiar }: { valor: string; alCambiar: (v: string) => void }) {
  const { t } = useTranslation()
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor="descripcion-defecto" className="font-bold">{t('defecto.descripcion')} <span className="font-semibold text-g600">({t('defecto.opcional')})</span></label>
      <textarea id="descripcion-defecto" className="campo min-h-20" maxLength={LARGO_DESCRIPCION} value={valor}
        placeholder={t('defecto.ejemplo')} onChange={(e) => alCambiar(e.target.value)} />
      <span className="self-end text-xs text-g600">{valor.length}/{LARGO_DESCRIPCION}</span>
    </div>
  )
}

// «Carros como este suelen tener…»: los problemas más comunes en carros de la misma versión y destino.
// Solo se muestra si hay con qué comparar; en ámbar si este tipo de carro falla más que la planta.
export function PistaDelLote({ cabina }: { cabina: string }) {
  const { t } = useTranslation()
  const perfil = usePerfilCarro(cabina).data
  // Solo lo que a estos carros les pasa claramente más que al resto: lo demás es lo normal de la planta.
  const propios = perfil?.problemas.filter((p) => p.propio) ?? []
  if (!perfil || perfil.nivel === 'SinDatos' || propios.length === 0) return null
  return (
    <div className={`caja ${perfil.nivel === 'Alto' ? 'caja-aviso' : 'caja-gris'} flex gap-2.5 text-sm`}>
      <Lightbulb className="mt-0.5 h-5 w-5 shrink-0" aria-hidden />
      <div>
        <b>{t('defecto.comoEste')}</b>{' '}
        {propios.map((p) => t('defecto.frecuente', {
          problema: nombreDefecto({ problema: p.problema, pieza: p.base === 'Soldadura' || p.base === 'Pintura' ? p.donde : null, sistema: p.base === 'Soldadura' || p.base === 'Pintura' ? null : p.donde, celda: null }),
          porcentaje: numero(p.porcentaje), planta: numero(p.porcentajePlanta),
        })).join(' · ')}
      </div>
    </div>
  )
}
