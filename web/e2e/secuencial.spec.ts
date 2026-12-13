import { expect, test, type APIRequestContext } from '@playwright/test'
import { api, diaMas, entrar, escanear, lectorUsb, nuevoEvento, tarjetaLibre, tarjetasLibres } from './ayudas.ts'

// Secuencial con fecha, base rodante (automático y manual), descripción del defecto,
// predicción por lote y resumen del turno, como los usa cada persona en su pantalla.
// Cada corrida usa un día lejano y lotes propios para no chocar con los datos del sembrador.
test.describe.configure({ mode: 'serial' })

const fecha = diaMas(100 + Math.floor(Math.random() * 250))
const sufijo = String(Date.now()).slice(-6)
const capturas = process.env.CAPTURAS ?? 'test-results/capturas'

interface CarroDia { cabina: string; estado: string; tarjeta: string | null }
const delDia = async (cliente: APIRequestContext, dia = fecha) =>
  (await (await cliente.get(`/api/secuencia/turno?fecha=${dia}`)).json() as { carros: CarroDia[] }).carros

test.beforeAll(async () => {
  const supervisor = await api('supervision.turno')
  const r = await supervisor.post('/api/secuencial', {
    data: {
      eventoId: nuevoEvento(), fecha, turno: 'A',
      filas: [
        { prefijo: 'AOM', lote: `A${sufijo}`, destino: 'MEX', version: 'KWID MY26 6A', cantidad: 4 },
        { prefijo: 'ABB', lote: `B${sufijo}`, destino: 'COL', version: '4X4', cantidad: 4 },
      ],
    },
  })
  expect(r.ok(), await r.text()).toBeTruthy()
})

test('base rodante: cada tarjeta toma el siguiente carro, la confirmación se queda y la lista no borra lo asignado', async ({ browser }) => {
  const pagina = await entrar(browser, 'atorres')
  await pagina.goto('/preparador')
  await pagina.locator('#fecha-secuencial').fill(fecha)
  const filas = pagina.locator('[data-lista-secuencial] [data-cabina]')
  await expect(filas).toHaveCount(8)
  await expect(pagina.locator('[data-estado="Pendiente"]')).toHaveCount(8)
  const cabinas = (await delDia(await api('atorres'))).map((c) => c.cabina)
  const tarjetas = await tarjetasLibres(await api('atorres'), 5)

  // Uno por uno con el lector USB: la lista crece y nunca se borra lo anterior.
  for (const [i, tarjeta] of tarjetas.slice(0, 3).entries()) {
    await pagina.getByRole('heading', { level: 1 }).click()
    await lectorUsb(pagina, tarjeta)
    const confirmacion = pagina.locator('.caja-ok').getByText(`${tarjeta} → cabina ${cabinas[i]}`, { exact: true })
    await expect(confirmacion).toBeVisible()
    await expect(pagina.locator('[data-estado="Asignado"]')).toHaveCount(i + 1)
    await expect(pagina.locator(`[data-cabina="${cabinas[i]}"]`)).toContainText(tarjeta)
  }
  // El destello verde dura lo suficiente para leerlo y se cierra al tocarlo; la caja de la última asignación se queda.
  await pagina.getByRole('heading', { level: 1 }).click()
  await lectorUsb(pagina, tarjetas[3])
  const destello = pagina.locator('div[role=status].bg-verde')
  await expect(destello).toBeVisible()
  await pagina.waitForTimeout(1500)
  await expect(destello).toBeVisible()
  await destello.click()
  await expect(destello).toHaveCount(0)
  const ultima = pagina.locator('.caja-ok').getByText(`${tarjetas[3]} → cabina ${cabinas[3]}`, { exact: true })
  await pagina.waitForTimeout(3000)
  await expect(ultima).toBeVisible()
  await expect(pagina.locator('.caja-ok')).toContainText(`A${sufijo} · 4 de 4`)
  await pagina.screenshot({ path: `${capturas}/base-rodante-asignado.png`, fullPage: true })

  // Una tarjeta que todavía lleva carro: aviso ámbar que se queda y dice en qué carro está.
  await pagina.getByRole('heading', { level: 1 }).click()
  await lectorUsb(pagina, tarjetas[0])
  await expect(pagina.locator('.caja-aviso')).toContainText(`${tarjetas[0]} ya estaba asignada`)
  await expect(pagina.locator('.caja-aviso')).toContainText(`cabina ${cabinas[0]}`)
  await expect(pagina.locator('[data-estado="Asignado"]')).toHaveCount(4)

  // Soldadura escanea tres carros y el primero sale al stock con su tarjeta: siguen todos en la lista.
  const inspector = await api('mcastro')
  for (const g of tarjetas.slice(0, 3)) expect((await inspector.post(`/api/tarjetas/${g}/lectura`, { data: { eventoId: nuevoEvento() } })).ok()).toBeTruthy()
  expect((await inspector.post(`/api/carros/${cabinas[0]}/vobo/Soldadura`, { data: { eventoId: nuevoEvento(), resultado: 'Ok' } })).ok()).toBeTruthy()
  await expect(pagina.locator('[data-estado="SalioDeSoldadura"]')).toHaveCount(1)
  await expect(pagina.locator('[data-estado="Asignado"]')).toHaveCount(3)
  await expect(pagina.locator(`[data-cabina="${cabinas[0]}"]`)).toContainText(`${tarjetas[0]} · salió de Soldadura`)

  // Modo manual: se lee la tarjeta y se elige el carro (el último del secuencial).
  await pagina.getByRole('radio', { name: /manual/ }).click()
  await pagina.getByRole('heading', { level: 1 }).click()
  await lectorUsb(pagina, tarjetas[4])
  await expect(pagina.getByText(`elija el carro para ${tarjetas[4]}`)).toBeVisible()
  await pagina.getByRole('button', { name: new RegExp(`^${cabinas[7]}`) }).click()
  await expect(pagina.locator('.caja-ok').getByText(`${tarjetas[4]} → cabina ${cabinas[7]}`, { exact: true })).toBeVisible()
  await expect(pagina.locator(`[data-cabina="${cabinas[7]}"]`)).toHaveAttribute('data-estado', 'Asignado')
  await expect(pagina.locator('[data-estado="Pendiente"]')).toHaveCount(3)
  await pagina.getByRole('radio', { name: /automático/ }).click()
})

test('base rodante en el celular: la lista y la confirmación caben en la pantalla', async ({ browser }) => {
  const celular = await entrar(browser, 'atorres', { celular: true })
  await celular.goto('/preparador')
  await celular.locator('#fecha-secuencial').fill(fecha)
  await expect(celular.locator('[data-lista-secuencial] [data-cabina]')).toHaveCount(8)
  const ancho = await celular.evaluate(() => document.documentElement.scrollWidth)
  expect(ancho).toBeLessThanOrEqual(390)
  await celular.screenshot({ path: `${capturas}/base-rodante-celular.png`, fullPage: true })
})

test('cargar el secuencial pegado de Excel: vista previa, errores por fila y lotes del día', async ({ browser }) => {
  const otraFecha = diaMas(400 + Math.floor(Math.random() * 200))
  const supervisor = await entrar(browser, 'supervision.turno')
  await supervisor.goto('/supervisor/secuencial')
  await supervisor.locator('#fecha-carga').fill(otraFecha)
  await supervisor.getByRole('radio', { name: 'turno tarde' }).click()
  const filas = (destino: string) => [
    'Prefijo\tLote\tDestino\tVersión\tCant\tSuma',
    `IB\t7${sufijo}\tCOL\tLOGAN\t4\t12`,
    `AON\t8${sufijo}\t${destino}\tKWID MY26 6A\t4`,
    `ABE 9${sufijo} ECU HR16 4X2 1`,
  ].join('\n')
  await supervisor.locator('#filas-secuencial').fill(filas('M'))
  await expect(supervisor.getByText('destino inválido')).toBeVisible()
  await expect(supervisor.getByRole('button', { name: /^cargar 3 lotes/ })).toBeDisabled()
  await supervisor.screenshot({ path: `${capturas}/secuencial-error.png`, fullPage: true })

  await supervisor.locator('#filas-secuencial').fill(filas('MEX'))
  await expect(supervisor.getByText('destino inválido')).toHaveCount(0)
  await supervisor.getByRole('button', { name: 'cargar 3 lotes (9 carros)' }).click()
  await expect(supervisor.getByText(/^Se cargaron 3 lotes \(9 carros\)/)).toBeVisible()
  await expect(supervisor.getByText(`AON 8${sufijo} · KWID MY26 6A · MEX`)).toBeVisible()
  await expect(supervisor.getByText(`ABE 9${sufijo} · HR16 4X2 · ECU`)).toBeVisible()
  await supervisor.screenshot({ path: `${capturas}/secuencial-cargado.png`, fullPage: true })

  // Corregir: se borra un lote que todavía no tiene carros en la línea, con confirmación.
  await supervisor.getByRole('button', { name: `borrar el lote ABE 9${sufijo}` }).click()
  await supervisor.getByRole('button', { name: 'sí, borrar' }).click()
  await expect(supervisor.getByText(`ABE 9${sufijo} · HR16 4X2 · ECU`)).toHaveCount(0)
  expect((await delDia(await api('supervision.turno'), otraFecha)).length).toBe(8)
})

test('la descripción opcional llega al recuperador y a la hoja de garantía', async ({ browser }) => {
  const preparador = await api('atorres')
  const tarjeta = await tarjetaLibre(preparador)
  const a = await (await preparador.post(`/api/tarjetas/${tarjeta}/asignar`, { data: { eventoId: nuevoEvento(), fecha } })).json() as { cabina: string }
  const inspector = await api('mcastro')
  await inspector.post(`/api/tarjetas/${tarjeta}/lectura`, { data: { eventoId: nuevoEvento() } })

  const operario = await entrar(browser, 'jperez', { celular: true })
  await operario.goto(`/operario/carro/${a.cabina}`)
  await operario.getByRole('button', { name: /^LDER · / }).click()
  await operario.getByRole('button', { name: 'proyección de soldadura', exact: true }).click()
  await expect(operario.getByText('descripción (opcional)')).toBeVisible()
  await operario.getByLabel(/descripción/).fill('chispa grande junto al marco')
  await expect(operario.getByText('28/300')).toBeVisible()
  await operario.screenshot({ path: `${capturas}/operario-descripcion.png`, fullPage: true })
  await operario.getByRole('button', { name: 'enviar', exact: true }).click()
  await expect(operario).toHaveURL(/\/operario\/enviado$/)

  // Sin descripción también se puede enviar.
  await operario.goto(`/operario/carro/${a.cabina}`)
  await operario.getByRole('button', { name: /^TRA · / }).click()
  await operario.getByRole('button', { name: 'deformación de chapa', exact: true }).click()
  await operario.getByRole('button', { name: 'enviar', exact: true }).click()
  await expect(operario).toHaveURL(/\/operario\/enviado$/)

  const carro = await (await inspector.get(`/api/carros/${a.cabina}`)).json() as { defectos: { id: string; descripcion: string | null; problema: string }[] }
  expect(carro.defectos.map((d) => d.descripcion).sort()).toEqual(['chispa grande junto al marco', null].sort())
  for (const d of carro.defectos) await inspector.post(`/api/defectos/${d.id}/confirmar`, { data: { eventoId: nuevoEvento() } })

  const recuperador = await entrar(browser, 'rgomez', { celular: true })
  await recuperador.goto('/recuperador/escanear')
  await escanear(recuperador, tarjeta)
  await expect(recuperador).toHaveURL(new RegExp(`/recuperador/carro/${a.cabina}$`))
  await expect(recuperador.getByText('«chispa grande junto al marco»')).toBeVisible()

  const garantia = await entrar(browser, 'cmejia')
  await garantia.goto(`/garantia/hoja/${a.cabina}?vista=1`)
  await expect(garantia.getByText('«chispa grande junto al marco»')).toBeVisible()
})

test('tablero: lotes del día con lo que suele fallar y resumen del turno para imprimir', async ({ browser }) => {
  const supervisor = await entrar(browser, 'supervision.turno')
  await supervisor.goto('/supervisor/prediccion')
  await expect(supervisor.getByRole('heading', { name: 'lotes del día: qué suele fallar' })).toBeVisible()
  await expect(supervisor.locator('section').filter({ hasText: 'lotes del día' }).locator('tbody tr').first()).toBeVisible()
  await supervisor.getByRole('heading', { name: 'lotes del día: qué suele fallar' }).scrollIntoViewIfNeeded()
  await supervisor.screenshot({ path: `${capturas}/tablero-lotes.png`, fullPage: true })

  // El resumen, el secuencial y el turno anterior viven en el menú del tablero.
  await supervisor.getByRole('button', { name: /menú/ }).click()
  await supervisor.getByRole('link', { name: 'resumen del turno' }).click()
  await expect(supervisor).toHaveURL(/\/supervisor\/resumen$/)
  await expect(supervisor.getByRole('heading', { name: /^resumen del turno (mañana|tarde) · / })).toBeVisible()
  await expect(supervisor.getByText(/^Se planearon \d+ carros para este turno\./)).toBeVisible()
  await supervisor.getByRole('button', { name: 'turno mañana' }).click()
  await expect(supervisor.getByRole('heading', { name: /^resumen del turno mañana · / })).toBeVisible()
  await supervisor.screenshot({ path: `${capturas}/resumen-turno.png`, fullPage: true })
})
