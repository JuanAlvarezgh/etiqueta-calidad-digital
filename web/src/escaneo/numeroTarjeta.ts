// Saca el número de tarjeta (T-0457) de lo que llegue: la URL del QR o del NFC, o lo que escribe
// el lector USB. Un lector configurado con teclado de EE. UU. sobre Windows en español cambia
// «:», «/» y «-», así que no se depende de la URL completa: basta con la T y los cuatro dígitos.
export function numeroTarjeta(texto: string): string | null {
  const m = texto.match(/T\W?(\d{4})(?!\d)/i)
  return m ? `T-${m[1]}` : null
}
