import { expect, test } from '@playwright/test'
import { api, entrar, escanear, nuevoEvento, tarjetaLibre } from './ayudas.ts'

interface Movimiento { accion: string; hora: string }
interface Defecto { id: string; problema: string; estado: string; historial: Movimiento[] }

// El celular pierde la red en medio del trabajo: el escaneo y el sello quedan en el dispositivo y, al volver
// la red, llegan una sola vez, en orden y con la hora en que se hicieron.
test('sin red: el sello queda en el celular y llega una sola vez con su hora', async ({ browser }) => {
  // Preparación por la API: un carro en Soldadura con un defecto pendiente.
  const preparador = await api('atorres')
  const tarjeta = await tarjetaLibre(preparador)
  const { cabina } = await (await preparador.post(`/api/tarjetas/${tarjeta}/asignar`, { data: { eventoId: nuevoEvento() } })).json() as { cabina: string }
  const inspector = await api('mcastro')
  expect((await inspector.post(`/api/tarjetas/${tarjeta}/lectura`, { data: { eventoId: nuevoEvento(), uidNfc: null } })).ok()).toBeTruthy()
  const conDefecto = await inspector.post(`/api/carros/${cabina}/defectos`,
    { data: { eventoId: nuevoEvento(), base: 'Soldadura', pieza: 'PDI', celda: '3C', problema: 'pestaña deformada' } })
  const defecto = ((await conDefecto.json()) as { defectos: Defecto[] }).defectos.find((d) => d.problema === 'pestaña deformada')!

  // El recuperador abre el carro con red y luego la pierde.
  const recuperador = await entrar(browser, 'rgomez', { celular: true })
  await recuperador.goto(`/recuperador/carro/${cabina}`)
  await expect(recuperador.getByText('PDI 3C · pestaña deformada')).toBeVisible()
  await recuperador.context().setOffline(true)

  await recuperador.getByRole('button', { name: 'escanear tarjeta' }).click()
  await escanear(recuperador, tarjeta)
  await recuperador.getByRole('button', { name: 'recuperado: poner mi sello' }).click()
  await expect(recuperador.getByText('2 registros guardados en el dispositivo', { exact: false })).toBeVisible()
  await expect(recuperador.getByText('sellado · sin enviar')).toBeVisible()

  // Pasa un rato sin red; al volver, la cola se envía sola.
  await recuperador.waitForTimeout(2_000)
  const vuelveLaRed = Date.now()
  await recuperador.context().setOffline(false)
  await expect(recuperador.getByText('registros guardados', { exact: false })).toHaveCount(0, { timeout: 30_000 })
  await expect(recuperador.getByText(/^Sellado por R\. Gómez/)).toBeVisible()

  const carro = await (await inspector.get(`/api/carros/${cabina}`)).json() as { defectos: Defecto[] }
  const final = carro.defectos.find((d) => d.id === defecto.id)!
  const sellos = final.historial.filter((m) => m.accion === 'Recuperado')
  expect(final.estado).toBe('Recuperado')
  expect(sellos).toHaveLength(1)
  expect(new Date(sellos[0].hora).getTime()).toBeLessThan(vuelveLaRed)
})
