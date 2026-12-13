import { expect, test } from '@playwright/test'
import { CLAVE } from './ayudas.ts'

// «Mantener la cuenta activa»: la sesión sobrevive a cerrar el navegador hasta que termina el turno.
// Sin marcarla, la cookie es de sesión. La elección se recuerda en el dispositivo.
for (const mantener of [true, false]) {
  test(`al entrar ${mantener ? 'con' : 'sin'} «mantener la cuenta activa»`, async ({ browser }) => {
    const contexto = await browser.newContext()
    const pagina = await contexto.newPage()
    await pagina.goto('/')
    await pagina.locator('#usuario').fill('mcastro')
    await pagina.locator('#contrasena').fill(CLAVE)
    const casilla = pagina.getByLabel('mantener la cuenta activa')
    await expect(casilla).not.toBeChecked()
    if (mantener) await casilla.check()
    await pagina.locator('button[type=submit]').click()
    await pagina.waitForURL((u) => u.pathname !== '/')

    const cookie = (await contexto.cookies()).find((c) => c.name === 'etiqueta.sesion')!
    if (mantener) expect(cookie.expires).toBeGreaterThan(Date.now() / 1000)
    else expect(cookie.expires).toBe(-1)
    expect(await pagina.evaluate(() => localStorage.getItem('mantenerCuenta'))).toBe(mantener ? '1' : '0')
    await contexto.close()
  })
}
