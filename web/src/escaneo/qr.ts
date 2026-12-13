import { BrowserQRCodeReader, type IScannerControls } from '@zxing/browser'
import { numeroTarjeta } from './numeroTarjeta'

// QR con la cámara. BarcodeDetector no existe en Safari, por eso se usa ZXing, que funciona en ambos.
export async function escanearQr(video: HTMLVideoElement, alLeer: (tarjeta: string) => void): Promise<IScannerControls> {
  const lector = new BrowserQRCodeReader(undefined, { delayBetweenScanAttempts: 150 })
  let leido = false
  let controles: IScannerControls | undefined
  controles = await lector.decodeFromConstraints(
    { video: { facingMode: { ideal: 'environment' } }, audio: false },
    video,
    (resultado) => {
      if (leido || !resultado) return
      const tarjeta = numeroTarjeta(resultado.getText())
      if (!tarjeta) return
      leido = true
      controles?.stop()
      alLeer(tarjeta)
    },
  )
  if (leido) controles.stop()
  return controles
}
