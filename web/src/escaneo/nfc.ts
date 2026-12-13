import { CapacitorNfc, type NdefRecord, type NfcEvent } from '@capgo/capacitor-nfc'
import { esNativa, sistema } from '@/nativo/plataforma'
import { numeroTarjeta } from './numeroTarjeta'

// NFC: en la app instalada, con el lector nativo (Android y iPhone). En la web, Web NFC, que solo existe en
// Chrome para Android con HTTPS; scan() tiene que llamarse desde un toque del usuario.
// Además del número grabado, se envía el número de serie de fábrica del chip para detectar copias.
export const hayNfc = () => esNativa || (typeof window !== 'undefined' && 'NDEFReader' in window)

// En el iPhone el sistema muestra su propia hoja de lectura: no hace falta dejar la sesión abierta.
export const nfcConHojaDelSistema = () => sistema === 'ios'

// En la app de Android el lector queda escuchando apenas se abre el escáner: se acerca la tarjeta y listo,
// sin tocar ningún botón. En la web (Web NFC) y en el iPhone hace falta un toque para empezar.
export const nfcSinToque = () => esNativa && sistema === 'android'

export type EstadoNfc = 'listo' | 'apagado' | 'no-hay'

// Si el celular no tiene NFC no se ofrece; si lo tiene apagado, se ofrece abrir el ajuste para encenderlo.
export async function estadoNfc(): Promise<EstadoNfc> {
  if (!esNativa) return hayNfc() ? 'listo' : 'no-hay'
  try {
    const { status } = await CapacitorNfc.getStatus()
    return status === 'NO_NFC' ? 'no-hay' : status === 'NFC_DISABLED' ? 'apagado' : 'listo'
  } catch {
    return 'no-hay'
  }
}

export const abrirAjustesNfc = () => CapacitorNfc.showSettings().catch(() => undefined)

interface RegistroNdef { recordType: string; data?: DataView }
interface LecturaNdef { serialNumber?: string; message: { records: RegistroNdef[] } }

const hex = (bytes: number[]) => bytes.map((b) => b.toString(16).padStart(2, '0')).join('').toUpperCase()

// Lo grabado en la tarjeta es la dirección https://<dominio>/t/T-0457. Basta con encontrar el número.
function numeroDelChip(evento: NfcEvent): string | null {
  for (const registro of evento.tag?.ndefMessage ?? []) {
    const tarjeta = numeroTarjeta(new TextDecoder().decode(new Uint8Array(registro.payload)))
    if (tarjeta) return tarjeta
  }
  return null
}

const chipDe = (evento: NfcEvent) => (evento.tag?.id?.length ? hex(evento.tag.id) : undefined)

function leerEvento(evento: NfcEvent): { tarjeta: string; uid?: string } | null {
  const tarjeta = numeroDelChip(evento)
  return tarjeta ? { tarjeta, uid: chipDe(evento) } : null
}

// ---------------------------------------------------------------- Programar tarjetas (solo la app de Android)

export const sePuedeGrabar = () => esNativa && sistema === 'android'

// Registro NDEF de dirección (tipo «U»), con «https://» abreviado en un byte como lo graban todas las apps:
// así cualquier celular, con o sin la app, la abre al acercar la tarjeta.
const PREFIJOS: [string, number][] = [['https://www.', 0x02], ['http://www.', 0x01], ['https://', 0x04], ['http://', 0x03]]
export function registroDireccion(direccion: string): NdefRecord {
  const [prefijo, codigo] = PREFIJOS.find(([p]) => direccion.startsWith(p)) ?? ['', 0x00]
  return { tnf: 1, type: [0x55], id: [], payload: [codigo, ...new TextEncoder().encode(direccion.slice(prefijo.length))] }
}

// Lo que trae la tarjeta que se acercó: su chip, el número que tenga grabado y si todavía se puede grabar.
export interface ChipCerca { chip?: string; tarjeta: string | null; bloqueada: boolean }

// La app queda escuchando hasta que se cancele: cada vez que se acerca una tarjeta, llega con su chip.
export async function escucharChips(alAcercar: (c: ChipCerca) => void, senal: AbortSignal) {
  if (!sePuedeGrabar() || (await estadoNfc()) !== 'listo') throw new Error('sin NFC')
  const oyente = await CapacitorNfc.addListener('nfcEvent', (evento) =>
    alAcercar({ chip: chipDe(evento), tarjeta: numeroDelChip(evento), bloqueada: evento.tag?.isWritable === false }))
  await CapacitorNfc.startScanning({ invalidateAfterFirstRead: false })
  const terminar = () => {
    void oyente.remove()
    void CapacitorNfc.stopScanning().catch(() => undefined)
  }
  if (senal.aborted) terminar()
  else senal.addEventListener('abort', terminar, { once: true })
}

// Graba la dirección en la tarjeta que se acaba de acercar: tiene que seguir contra el celular.
export const grabarDireccion = (direccion: string) => CapacitorNfc.write({ records: [registroDireccion(direccion)], allowFormat: true })

export async function leerNfc(alLeer: (tarjeta: string, uid?: string) => void, senal: AbortSignal, aviso = '') {
  if (esNativa) {
    if ((await estadoNfc()) !== 'listo') throw new Error('sin NFC')
    const oyente = await CapacitorNfc.addListener('nfcEvent', (evento) => {
      const leido = leerEvento(evento)
      if (leido) alLeer(leido.tarjeta, leido.uid)
    })
    await CapacitorNfc.startScanning({ invalidateAfterFirstRead: true, alertMessage: aviso })
    senal.addEventListener('abort', () => {
      void oyente.remove()
      void CapacitorNfc.stopScanning().catch(() => undefined)
    }, { once: true })
    return
  }

  if (!('NDEFReader' in window)) throw new Error('sin NFC')
  const Lector = (window as unknown as { NDEFReader: new () => EventTarget & { scan(o: { signal: AbortSignal }): Promise<void> } }).NDEFReader
  const lector = new Lector()
  await lector.scan({ signal: senal })
  lector.addEventListener('reading', (evento) => {
    const lectura = evento as unknown as LecturaNdef
    for (const registro of lectura.message.records) {
      if ((registro.recordType === 'url' || registro.recordType === 'text') && registro.data) {
        const tarjeta = numeroTarjeta(new TextDecoder().decode(registro.data))
        if (tarjeta) {
          alLeer(tarjeta, lectura.serialNumber?.replaceAll(':', '').toUpperCase())
          return
        }
      }
    }
  }, { signal: senal })
}
