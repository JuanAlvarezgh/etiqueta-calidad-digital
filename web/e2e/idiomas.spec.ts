import { expect, test } from '@playwright/test'
import { entrar, escanear, textos } from './ayudas.ts'

// La interfaz y los mensajes del servidor salen en el idioma que la persona elige al entrar.
for (const idioma of ['pt', 'en', 'ko', 'fr']) {
  test(`operario en ${idioma}: la pantalla y los errores del servidor en su idioma`, async ({ browser }) => {
    const t = textos(idioma) as { operario: Record<string, string>; servidor: { tarjeta: Record<string, string> } }
    const operario = await entrar(browser, 'jperez', { idioma, celular: true })
    await expect(operario.getByRole('heading', { name: t.operario.vePregunta })).toBeVisible()

    await operario.goto('/operario/escanear')
    await escanear(operario, 'T-9999')
    await expect(operario.getByRole('alert')).toHaveText(t.servidor.tarjeta.noRegistrada.replace('{{numero}}', 'T-9999'))
  })
}
