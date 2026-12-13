import type { ListaCatalogo } from '@/api/catalogos'
import type { BaseLinea } from '@/api/consultas'

// Lo fijo de la hoja: las zonas del dibujo, los 18 sistemas del formato y los puestos de control.
// Las listas que cambia calidad (problemas, anomalías, planes de vigilancia…) vienen de administración.

// Zonas del dibujo de piezas de la hoja, en porcentaje de la imagen (500 x 824).
export interface Pieza { codigo: string; nombre: string; x: number; y: number; w: number; h: number }

export const PIEZAS: Pieza[] = [
  { codigo: 'TOR', nombre: 'vista frontal · torpedo', x: 14, y: 3.6, w: 31, h: 18.8 },
  { codigo: 'CAP', nombre: 'frente con capó abierto', x: 60, y: 3, w: 29, h: 20 },
  { codigo: 'LIZO', nombre: 'costado izquierdo', x: 17, y: 24.3, w: 13, h: 19.4 },
  { codigo: 'SUP', nombre: 'techo', x: 42, y: 22.5, w: 18, h: 24.3 },
  { codigo: 'LDER', nombre: 'costado derecho', x: 72, y: 24.9, w: 14, h: 19.4 },
  { codigo: 'PDI', nombre: 'puerta delantera izquierda', x: 2, y: 46.1, w: 28, h: 21.8 },
  { codigo: 'TRA', nombre: 'parte trasera', x: 32, y: 49.2, w: 36, h: 18.2 },
  { codigo: 'PDD', nombre: 'puerta delantera derecha', x: 71, y: 46.7, w: 23, h: 21.2 },
  { codigo: 'PTI', nombre: 'puerta trasera izquierda', x: 3, y: 71.6, w: 29, h: 27.9 },
  { codigo: 'COMP', nombre: 'compuerta abierta', x: 34, y: 69.8, w: 32, h: 27.3 },
  { codigo: 'PTD', nombre: 'puerta trasera derecha', x: 68, y: 71.6, w: 30, h: 27.9 },
]

export const pieza = (codigo?: string | null) => PIEZAS.find((p) => p.codigo === codigo)

// Cuadrícula de cada pieza: configurable, porque hay stickers con columnas más allá de la F («LIZO 1H»).
export const CUADRICULA = { filas: 4, columnas: 'ABCDEFGH' }

// Los 18 sistemas del reverso de la hoja, con lo que hay que controlar después de recuperar.
export const SISTEMAS: [string, string][] = [
  ['pintura', 'aspecto después del secado: deformaciones, brillo y textura'],
  ['ruidos', 'según la zona del vehículo'],
  ['latonería', 'aspecto después del trabajo: deformaciones, brillo y textura'],
  ['entrada de agua', 'que la cabina no tenga agua'],
  ['aire acondicionado', 'enfriamiento en la manguera y dentro del vehículo'],
  ['tablero de bordo', 'ventiletas, conectores y apriete de tornillos'],
  ['paneles y guarnecidos', 'conexión de los conectores y que no entre agua'],
  ['parabrisas o lunetas', 'que la cabina no tenga agua'],
  ['frenos', 'nivel de líquido, apriete de racores y sensores ABS'],
  ['motor y caja', 'niveles, conectores y apriete de tornillos'],
  ['trenes delantero y trasero', 'niveles, apriete y alineación de volante y ruedas'],
  ['volante', 'pito, alineación, apriete con torquímetro y conexión del airbag'],
  ['cableados', 'referencia de cada cableado y conexión de cada conector'],
  ['radio', 'cambiar el código, dejar el manual y garantizar la conexión'],
  ['faros y stop', 'conexión, apriete y altura de los faros'],
  ['eléctricos', 'que lo reportado funcione y revisar las piezas intervenidas'],
  ['ajustes', 'recuperación, aspecto y pintura general'],
  ['otros', 'cargar la batería según el tiempo de espera'],
]

export const instruccionDe = (sistema?: string | null) => SISTEMAS.find(([s]) => s === sistema)?.[1]

// En Soldadura y Pintura se toca la pieza en el dibujo; en Ensamble y MADC se elige el sistema.
export const usaDibujo = (base: BaseLinea | null | undefined) => base === 'Soldadura' || base === 'Pintura'

// Lo que hay que controlar después de recuperar un defecto marcado en el dibujo.
export const instruccionDePieza = (base: BaseLinea) =>
  base === 'Pintura' ? instruccionDe('pintura') : instruccionDe('latonería')

// Puestos de Ensamble (datos del carro) y controles finales en serie, con el tipo de recuadro de la hoja.
// Los resultados de máquina son de ejemplo: en la planta llegan del equipo cuando exporte sus datos.
export type TipoPuesto = 'dato' | 'maquina' | 'vobo' | 'plan'

export interface Puesto {
  id: 'Motor' | 'Llaves' | 'Pev' | 'Alineacion' | 'Rodaje' | 'Pista' | 'Guaje' | 'Pesd' | 'Vigilancia'
  nombre: string
  grupo: 'ensamble' | 'finales'
  tipo: TipoPuesto
  cara: string
  etiquetas?: string[]
  resultados?: [string, string][]
  // Anomalías del NOK o planes de vigilancia: los define calidad.
  lista?: ListaCatalogo
}

export const PUESTOS: Puesto[] = [
  { id: 'Motor', nombre: 'n.º de motor', grupo: 'ensamble', tipo: 'dato', cara: 'frente, cabecera', etiquetas: ['placa del motor'] },
  { id: 'Llaves', nombre: 'llaves', grupo: 'ensamble', tipo: 'dato', cara: 'reverso', etiquetas: ['llave 1', 'llave 2'] },
  { id: 'Pev', nombre: 'PEV · programación eléctrica', grupo: 'finales', tipo: 'maquina', cara: 'frente',
    resultados: [['calculadores programados', '12 de 12'], ['versión de software', 'la de la configuración del carro'], ['códigos de falla', 'sin códigos']] },
  { id: 'Alineacion', nombre: 'alineación', grupo: 'finales', tipo: 'maquina', cara: 'frente',
    resultados: [['convergencia delantera', '0,10°'], ['caída delantera', '−0,45°'], ['volante', 'centrado']] },
  { id: 'Rodaje', nombre: 'banco de rodaje', grupo: 'finales', tipo: 'maquina', cara: 'frente',
    resultados: [['frenado delantero', 'dentro de rango'], ['frenado trasero', 'dentro de rango'], ['velocímetro', '±2 %'], ['ABS', 'sin falla']] },
  { id: 'Pista', nombre: 'pista de prueba', grupo: 'finales', tipo: 'vobo', cara: 'reverso', lista: 'AnomaliasPista' },
  { id: 'Guaje', nombre: 'guaje · bajo piso', grupo: 'finales', tipo: 'vobo', cara: 'reverso', lista: 'AnomaliasGuaje' },
  { id: 'Pesd', nombre: 'PESD · evaluación estática y dinámica', grupo: 'finales', tipo: 'vobo', cara: 'reverso', lista: 'AnomaliasPesd' },
  { id: 'Vigilancia', nombre: 'planes de vigilancia', grupo: 'finales', tipo: 'plan', cara: 'reverso', lista: 'PlanesVigilancia' },
]

// Cada cuenta de controles lleva su puesto habitual («PEV», «n.º de motor · llaves»); la de relevo no tiene.
export function puestoDeCuenta(puesto: string | null | undefined): Puesto['id'] | undefined {
  if (!puesto) return undefined
  return PUESTOS.find((p) => p.nombre === puesto || p.nombre.startsWith(`${puesto} ·`) || puesto.startsWith(p.nombre))?.id
}

export const CARGA_BATERIA: Record<string, string> = {
  UnMinuto: '1 minuto', TreintaMinutos: '30 minutos', OchoHoras: '8 horas', CambioDeBateria: 'cambio de batería',
}

// Modelos que se ensamblan en Envigado. El modelo sale de la versión del secuencial, con la misma regla
// que el servidor: si no se reconoce, la persona lo elige en la fila.
export const MODELOS = ['Duster', 'Kwid', 'Logan', 'Sandero', 'Stepway'] as const

export function modeloDeVersion(version: string): string | null {
  const v = version.toUpperCase()
  if (v.includes('KWID')) return 'Kwid'
  if (v.includes('LOGAN')) return 'Logan'
  if (v.includes('STEPWAY')) return 'Stepway'
  if (v.includes('SANDERO')) return 'Sandero'
  if (['DUSTER', '4X4', '4X2', 'HR16', 'HR13', 'CVT'].some((x) => v.includes(x))) return 'Duster'
  return null
}
