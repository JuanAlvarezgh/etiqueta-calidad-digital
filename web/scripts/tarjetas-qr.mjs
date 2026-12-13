// Hoja para imprimir las tarjetas físicas con su QR, en tamaño real (85,5 × 54 mm, horizontales), las 10 en un A4.
// Con ?imprenta las deja una por página del tamaño exacto de la tarjeta, para la imprenta de PVC.
// El QR lleva la dirección del dominio: la app lee el número desde ya, y la cámara del celular abre el carro
// cuando el dominio esté publicado.
//   node scripts/tarjetas-qr.mjs            → documentos/tarjetas-qr.html con T-0901 a T-0910
//   node scripts/tarjetas-qr.mjs 901 10     → desde qué número y cuántas
import { writeFileSync } from 'node:fs'
import zxing from '@zxing/library'

const { QRCodeDecoderErrorCorrectionLevel, QRCodeEncoder } = zxing

const DOMINIO = 'https://etiqueta.example.com'
const desde = Number(process.argv[2] ?? 901)
const cuantas = Number(process.argv[3] ?? 10)
const numeros = Array.from({ length: cuantas }, (_, i) => `T-${String(desde + i).padStart(4, '0')}`)


// QR con corrección de errores M (aguanta rayones y algo de suciedad) y margen de 4 módulos.
function qr(texto) {
  const m = QRCodeEncoder.encode(texto, QRCodeDecoderErrorCorrectionLevel.M).getMatrix()
  const n = m.getWidth(), borde = 4, lado = n + borde * 2
  let d = ''
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (m.get(x, y) === 1) d += `M${x + borde} ${y + borde}h1v1h-1z`
  return `<svg class="qr" viewBox="0 0 ${lado} ${lado}" shape-rendering="crispEdges" aria-hidden="true"><rect width="${lado}" height="${lado}" fill="#fff"/><path d="${d}" fill="#000"/></svg>`
}

const tarjeta = (numero) => `
    <article class="tarjeta" aria-label="Tarjeta ${numero}">
      <div class="ranura"></div>
      ${qr(`${DOMINIO}/t/${numero}`)}
      <div class="datos">
        <header>
          <svg class="rombo" viewBox="0 0 20 30" aria-hidden="true"><rect x="1.2" y="1.2" width="17.6" height="27.6" rx="2.6" fill="none" stroke="#000" stroke-width="2.2"/><rect x="6.5" y="4.4" width="7" height="2" rx="1"/><path d="M4.6 16.2l3.6 3.6 7.2-7.6" fill="none" stroke="#000" stroke-width="2.6"/></svg>
          <div><b>Etiqueta de garantía</b><span>tarjeta reutilizable · calidad</span></div>
        </header>
        <div class="numero">${numero}</div>
        <footer>Escanee con la app · tarjeta reutilizable<br>No la retire del carro hasta MADC</footer>
      </div>
    </article>`

const html = `<!doctype html>
<html lang="es">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Tarjetas con QR</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; background: #f1f1f2; color: #000; font: 16px/1.4 "Manrope", system-ui, "Segoe UI", sans-serif; }
  .ayuda { max-width: 1100px; margin: 0 auto; padding: 24px 20px 8px; }
  .ayuda h1 { margin: 0 0 6px; font-size: 28px; }
  .ayuda p { margin: 4px 0; color: #44464b; max-width: 820px; }
  .ayuda button { margin-top: 12px; min-height: 48px; padding: 0 20px; border: 0; background: #000; color: #fff; font: inherit; font-weight: 800; cursor: pointer; }
  .hoja { display: grid; grid-template-columns: repeat(2, 85.5mm); gap: 2mm; justify-content: center; padding: 16px; }
  .tarjeta { width: 85.5mm; height: 54mm; background: #fff; border: 0.3mm dashed #9a9da3; border-radius: 3mm; padding: 7.5mm 4mm 3mm 3mm;
    display: flex; gap: 3mm; position: relative; break-inside: avoid; overflow: hidden; }
  .ranura { position: absolute; top: 2.6mm; left: 50%; width: 12mm; height: 3mm; margin-left: -6mm; border: 0.3mm solid #000; border-radius: 1.5mm; }
  .qr { width: 41mm; height: 41mm; flex: none; margin-top: 0.5mm; }
  .datos { flex: 1; display: flex; flex-direction: column; min-width: 0; }
  header { display: flex; align-items: center; gap: 2mm; }
  .rombo { width: 5.5mm; height: 7.2mm; flex: none; }
  header b { display: block; font-size: 2.7mm; line-height: 1.15; white-space: nowrap; }
  header span { display: block; font-size: 2.2mm; color: #44464b; white-space: nowrap; }
  .numero { margin: auto 0; font-size: 8mm; font-weight: 800; line-height: 1; white-space: nowrap; }
  footer { font-size: 1.95mm; line-height: 1.3; color: #44464b; border-top: 0.8mm solid #efdf00; padding-top: 1.3mm; }
  @page { size: A4 portrait; margin: 8mm; }
  @media print {
    body { background: #fff; }
    .ayuda { display: none; }
    .hoja { padding: 0; }
  }
  /* Imprenta: una tarjeta por página, del tamaño exacto, sin línea de corte. */
  .imprenta .ayuda { display: none; }
  .imprenta .hoja { display: block; padding: 0; }
  .imprenta .tarjeta { border: 0; border-radius: 0; break-after: page; }
</style>
</head>
<body>
  <script>
    if (location.search.includes('imprenta')) {
      document.body.classList.add('imprenta')
      document.head.insertAdjacentHTML('beforeend', '<style>@page { size: 85.5mm 54mm; margin: 0 }</style>')
    }
  </script>
  <div class="ayuda">
    <h1>Tarjetas con QR · ${numeros[0]} a ${numeros.at(-1)}</h1>
    <p>Las ${cuantas} tarjetas empiezan libres en el buzón. Se preparan en base rodante: el preparador escanea una y el sistema la asigna al siguiente carro de la secuencia.</p>
    <p>Para imprimir: hoja A4 vertical, escala 100 % (sin «ajustar a la página»), y recortar por la línea punteada. Cada tarjeta mide 85,5 × 54 mm, como una tarjeta de identificación; la ranura de arriba es para colgarla del gancho. Para la imprenta de PVC está tarjetas-imprenta.pdf, una tarjeta por página.</p>
    <p>El QR lleva <b>${DOMINIO}/t/…</b>: la app lee el número desde ya; la cámara del celular abre el carro cuando el dominio esté publicado.</p>
    <button onclick="print()">imprimir</button>
  </div>
  <main class="hoja">${numeros.map(tarjeta).join('')}
  </main>
</body>
</html>
`

const salida = new URL('../../documentos/tarjetas-qr.html', import.meta.url)
writeFileSync(salida, html)
console.log(`${cuantas} tarjetas en documentos/tarjetas-qr.html`)
