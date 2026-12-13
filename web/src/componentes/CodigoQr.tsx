import { useEffect, useRef } from 'react'

// Código QR dibujado en SVG con el mismo zxing que lee la cámara. Se carga solo cuando se muestra.
export function CodigoQr({ texto, tamano = 180, etiqueta }: { texto: string; tamano?: number; etiqueta: string }) {
  const caja = useRef<HTMLDivElement>(null)
  useEffect(() => {
    let vivo = true
    void import('@zxing/browser').then(({ BrowserQRCodeSvgWriter }) => {
      if (!vivo || !caja.current) return
      const svg = new BrowserQRCodeSvgWriter().write(texto, tamano, tamano)
      svg.setAttribute('aria-hidden', 'true')
      caja.current.replaceChildren(svg)
    })
    return () => { vivo = false }
  }, [texto, tamano])
  return <div ref={caja} role="img" aria-label={etiqueta} className="bg-blanco" style={{ width: tamano, height: tamano }} />
}
