import { expect, test } from '@playwright/test'

const ANDROID = 'Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Mobile Safari/537.36'
const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'

// La página para instalar la app se abre sin entrar y abre la pestaña del teléfono de quien la visita.
test('la página de descarga es pública y muestra primero el teléfono que la abre', async ({ browser }) => {
  const enAndroid = await (await browser.newContext({ userAgent: ANDROID })).newPage()
  await enAndroid.goto('/descargar')
  await expect(enAndroid.getByRole('heading', { name: 'Etiqueta de calidad en su celular' })).toBeVisible()
  await expect(enAndroid.getByRole('tab', { name: 'Android' })).toHaveAttribute('aria-selected', 'true')
  await expect(enAndroid.getByRole('link', { name: 'Descargar para Android' })).toHaveAttribute('href', '/descargas/etiqueta-calidad.apk')
  await expect(enAndroid.getByText('¿Está en el computador?')).toHaveCount(0)

  const enIphone = await (await browser.newContext({ userAgent: IPHONE })).newPage()
  await enIphone.goto('/descargar')
  await expect(enIphone.getByRole('tab', { name: 'iPhone' })).toHaveAttribute('aria-selected', 'true')
  await expect(enIphone.getByText('Elija «Agregar a pantalla de inicio» en la lista.')).toBeVisible()

  // En el PC ofrece un QR para seguir en el celular, y se llega desde el ingreso de la web.
  const web = await browser.newPage()
  await web.goto('/')
  await web.getByRole('link', { name: 'instalar la app en el teléfono' }).click()
  await expect(web).toHaveURL(/\/descargar$/)
  await expect(web.getByRole('img', { name: 'Código QR para abrir esta página en el celular' }).locator('svg')).toBeVisible()
})
