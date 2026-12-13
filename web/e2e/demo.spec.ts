import { expect, test } from '@playwright/test'
import { api, asegurarCarrosDeHoy, entrar, nuevoEvento } from './ayudas.ts'

// El recorrido de prueba se marca solo con lo que registra el servidor, venga del aparato que venga.
test('el recorrido de prueba marca cada paso cuando llega la acción', async ({ browser }) => {
  await asegurarCarrosDeHoy()
  const guia = await entrar(browser, 'supervision.turno')
  await guia.goto('/demo')
  await guia.getByRole('button', { name: 'empezar el recorrido' }).click()
  await guia.getByRole('button', { name: 'listo, ya está' }).click()
  const hechos = guia.locator('li [aria-label="hecho"]')
  await expect(hechos).toHaveCount(1)

  // La guía sugiere una tarjeta libre; base rodante la cuelga.
  const sugerida = guia.getByText('Tarjeta libre para colgar').locator('b')
  await expect(sugerida).toHaveText(/^T-\d{4}$/)
  const tarjeta = (await sugerida.textContent())!
  const preparador = await api('atorres')
  const asignada = await preparador.post(`/api/tarjetas/${tarjeta}/asignar`, { data: { eventoId: nuevoEvento() } })
  expect(asignada.ok()).toBeTruthy()
  const { cabina } = await asignada.json() as { cabina: string }
  await expect(hechos).toHaveCount(2)
  await expect(guia.locator('section').filter({ has: guia.locator('#titulo-carro') }).getByText(`cabina ${cabina}`)).toBeVisible()
  await expect(guia.getByRole('img', { name: `Código QR de la tarjeta ${tarjeta}` }).locator('svg')).toBeVisible()

  // El inspector escanea y registra un defecto: aparece en la actividad en vivo y el paso se marca.
  const inspector = await api('mcastro')
  expect((await inspector.post(`/api/tarjetas/${tarjeta}/lectura`, { data: { eventoId: nuevoEvento() } })).ok()).toBeTruthy()
  expect((await inspector.post(`/api/carros/${cabina}/defectos`, {
    data: { eventoId: nuevoEvento(), base: 'Soldadura', pieza: 'LDER', celda: '2B', problema: 'proyección de soldadura' },
  })).ok()).toBeTruthy()
  await expect(hechos).toHaveCount(3)
  await expect(guia.getByText('registró un defecto: LDER 2B · proyección de soldadura')).toBeVisible()
})
