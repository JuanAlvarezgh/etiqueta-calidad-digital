import { expect, test, type Browser } from '@playwright/test'
import { api, CLAVE, entrar, nuevoEvento, tarjetaLibre } from './ayudas.ts'

// El QR y el NFC de la tarjeta llevan https://<dominio>/t/T-0457. La tarjeta se reutiliza: el enlace apunta
// a la tarjeta y la app abre el carro que la lleva ahora, en la pantalla de quien la escanea.
async function carroConTarjeta(): Promise<{ tarjeta: string; cabina: string }> {
  const preparador = await api('atorres')
  const tarjeta = await tarjetaLibre(preparador)
  const r = await preparador.post(`/api/tarjetas/${tarjeta}/asignar`, { data: { eventoId: nuevoEvento() } })
  return { tarjeta, cabina: ((await r.json()) as { cabina: string }).cabina }
}

let carro: { tarjeta: string; cabina: string }
test.beforeAll(async () => { carro = await carroConTarjeta() })

async function abrir(browser: Browser, usuario: string) {
  const pagina = await entrar(browser, usuario)
  await pagina.goto(`/t/${carro.tarjeta}`)
  return pagina
}

test('el inspector y el operario llegan a su vista del carro', async ({ browser }) => {
  await expect(await abrir(browser, 'mcastro')).toHaveURL(new RegExp(`/inspector/carro/${carro.cabina}$`))
  await expect(await abrir(browser, 'jperez')).toHaveURL(new RegExp(`/operario/carro/${carro.cabina}$`))
})

test('supervisor y garantía ven la hoja del carro sin dejar escaneo', async ({ browser }) => {
  const supervisor = await abrir(browser, 'supervision.turno')
  await expect(supervisor).toHaveURL(new RegExp(`/supervisor/carro/${carro.cabina}$`))
  await expect(supervisor.getByText('lo que le pasó al carro')).toBeVisible()

  const garantia = await abrir(browser, 'cmejia')
  await expect(garantia).toHaveURL(new RegExp(`/garantia/carro/${carro.cabina}$`))
  await expect(garantia.getByText('lo que le pasó al carro')).toBeVisible()
})

test('controles finales abre el carro en el puesto que recuerda la tableta', async ({ browser }) => {
  const control = await entrar(browser, 'dmesa')
  await control.goto('/controles')
  await control.getByRole('button', { name: /PEV/ }).click()
  await control.goto(`/t/${carro.tarjeta}`)
  await expect(control).toHaveURL(/\/controles\/Pev$/)
  await expect(control.getByRole('button', { name: 'otro carro' })).toBeVisible()
  await expect(control.locator('main').getByText(carro.cabina, { exact: true })).toBeVisible()
})

// Cada persona de controles tiene su puesto: en una tableta nueva abre directo el suyo.
test('cada cuenta de controles abre su propio puesto y el relevo elige', async ({ browser }) => {
  for (const [usuario, puesto] of [['jvargas', 'Motor'], ['sruiz', 'Pev'], ['kmontoya', 'Vigilancia']]) {
    // Al entrar, sin pasar por la lista: la tableta queda recordando ese puesto.
    const control = await entrar(browser, usuario)
    await expect(control).toHaveURL(new RegExp(`/controles/${puesto}$`))
  }
  const relevo = await entrar(browser, 'dmesa')
  await relevo.goto('/controles')
  await expect(relevo.getByRole('heading', { name: '¿en qué puesto está?' })).toBeVisible()
})

// Con la cámara del celular, sin haber entrado: primero el ingreso y después el carro.
test('sin sesión, el QR pide entrar y después abre el carro', async ({ browser }) => {
  const pagina = await (await browser.newContext()).newPage()
  await pagina.goto(`/t/${carro.tarjeta}`)
  await pagina.locator('#usuario').fill('mcastro')
  await pagina.locator('#contrasena').fill(CLAVE)
  await pagina.locator('button[type=submit]').click()
  await expect(pagina).toHaveURL(new RegExp(`/inspector/carro/${carro.cabina}$`))
})
