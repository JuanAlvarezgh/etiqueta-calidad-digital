import { expect, test } from '@playwright/test'
import { api, entrar, nuevoEvento, tarjetaLibre } from './ayudas.ts'

// En el celular, validar o rechazar una recuperación pide «¿Seguro?» y el botón espera 1,5 segundos:
// un toque de más no alcanza a firmar.
test('en el celular el OK y el NOK de una recuperación esperan 1,5 segundos antes de firmar', async ({ browser }) => {
  const preparador = await api('atorres')
  const tarjeta = await tarjetaLibre(preparador)
  const { cabina } = await (await preparador.post(`/api/tarjetas/${tarjeta}/asignar`, { data: { eventoId: nuevoEvento() } })).json() as { cabina: string }
  const inspectorApi = await api('mcastro')
  await inspectorApi.post(`/api/tarjetas/${tarjeta}/lectura`, { data: { eventoId: nuevoEvento() } })
  for (const [pieza, celda, problema] of [['LDER', '2B', 'proyección de soldadura'], ['PDD', '4B', 'pestaña deformada']]) {
    expect((await inspectorApi.post(`/api/carros/${cabina}/defectos`, { data: { eventoId: nuevoEvento(), base: 'Soldadura', pieza, celda, problema } })).ok()).toBeTruthy()
  }
  const recuperador = await api('rgomez')
  await recuperador.post(`/api/tarjetas/${tarjeta}/lectura`, { data: { eventoId: nuevoEvento() } })
  const carro = await (await recuperador.get(`/api/carros/${cabina}`)).json() as { defectos: { id: string }[] }
  for (const d of carro.defectos) await recuperador.post(`/api/defectos/${d.id}/recuperar`, { data: { eventoId: nuevoEvento() } })

  const celular = await entrar(browser, 'mcastro', { celular: true })
  await celular.goto(`/inspector/carro/${cabina}`)
  const fila = (texto: string) => celular.locator('main div').filter({ hasText: texto }).filter({ has: celular.getByRole('button', { name: 'NOK' }) }).last()

  // OK: la hoja pide confirmar y el botón queda bloqueado mientras cuenta.
  await fila('LDER 2B').getByRole('button', { name: 'OK · sellar' }).click()
  const hoja = celular.getByRole('alertdialog', { name: '¿Seguro?' })
  await expect(hoja).toBeVisible()
  await expect(hoja.getByRole('button', { name: /^espere [\d,.]+ s$/ })).toBeDisabled()
  await expect(hoja.getByRole('button', { name: 'sí, sellar OK MC' })).toBeEnabled({ timeout: 5_000 })
  await hoja.getByRole('button', { name: 'sí, sellar OK MC' }).click()
  await expect(hoja).toHaveCount(0)
  await expect(celular.locator('main').getByText('OK MC', { exact: true })).toBeVisible()

  // NOK: después del motivo, la misma espera; cancelar no cambia nada.
  await fila('PDD 4B').getByRole('button', { name: 'NOK' }).click()
  await celular.getByRole('button', { name: 'NOK: quedó igual' }).click()
  await expect(hoja.getByText('no pasa')).toBeVisible()
  await hoja.getByRole('button', { name: 'cancelar' }).click()
  await expect(hoja).toHaveCount(0)
  await celular.getByRole('button', { name: 'NOK: quedó igual' }).click()
  await expect(hoja.getByRole('button', { name: 'sí, marcar NOK' })).toBeEnabled({ timeout: 5_000 })
  await hoja.getByRole('button', { name: 'sí, marcar NOK' }).click()
  await expect.poll(async () => {
    const c = await (await recuperador.get(`/api/carros/${cabina}`)).json() as { defectos: { pieza: string; estado: string }[] }
    return c.defectos.map((d) => `${d.pieza}:${d.estado}`).sort()
  }).toEqual(['LDER:Validado', 'PDD:Pendiente'])
})
