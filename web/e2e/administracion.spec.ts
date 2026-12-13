import { expect, test } from '@playwright/test'
import { api, CLAVE, entrar, nuevoEvento } from './ayudas.ts'

// Calidad agrega un problema a la lista de Soldadura con su traducción: el celular del operario, abierto
// en coreano, lo ofrece en el acto, sin recargar.
test('un problema nuevo llega en vivo al celular, en su idioma', async ({ browser }) => {
  const sufijo = String(Date.now()).slice(-6)
  const texto = `rebaba de soldadura ${sufijo}`
  const coreano = `용접 버 ${sufijo}`

  const operario = await entrar(browser, 'jperez', { idioma: 'ko', celular: true })
  await operario.goto('/operario/carro/00000/problema?pieza=LDER')
  await expect(operario.getByRole('button', { name: '용접 스패터' })).toBeVisible()

  const admin = await entrar(browser, 'admin.ti')
  await admin.goto('/admin/catalogos')
  const agregar = admin.locator('form').filter({ hasText: 'agregar a la lista' })
  await agregar.getByLabel('español (lo que se guarda)').fill(texto)
  await agregar.getByLabel('coreano').fill(coreano)
  await agregar.getByRole('button', { name: 'agregar' }).click()
  await expect(admin.getByText(texto, { exact: true })).toBeVisible()

  try {
    await expect(operario.getByRole('button', { name: coreano })).toBeVisible()
  } finally {
    const cliente = await api('admin.ti')
    const valores = await (await cliente.get('/api/admin/catalogos')).json() as { id: string; texto: string; pt: string | null; en: string | null; ko: string | null }[]
    const v = valores.find((x) => x.texto === texto)!
    await cliente.put(`/api/admin/catalogos/valores/${v.id}`, { data: { eventoId: nuevoEvento(), pt: v.pt, en: v.en, ko: v.ko, activo: false } })
  }
})

// Un celular perdido: administración cierra las sesiones de la persona y el celular vuelve al ingreso solo.
test('cerrar las sesiones de una persona la saca del celular al instante', async ({ browser }) => {
  const operario = await entrar(browser, 'jperez', { celular: true })
  await expect(operario.getByRole('heading', { name: '¿ve un problema?' })).toBeVisible()

  const admin = await entrar(browser, 'admin.ti')
  await admin.goto('/admin/personas')
  await admin.getByPlaceholder('buscar por nombre, usuario o sello').fill('jperez')
  await admin.getByRole('button', { name: /J\. Pérez/ }).click()
  await admin.getByRole('button', { name: /^cerrar sus? .*sesi/ }).click()
  await admin.getByRole('button', { name: 'confirmar' }).click()

  await expect(operario.getByText('Administración cerró su sesión en este dispositivo. Entre de nuevo.')).toBeVisible({ timeout: 15_000 })
  await expect(operario.locator('#usuario')).toBeVisible()
})

// Una persona nueva: administración crea la cuenta, entrega la clave temporal y la persona pone la suya al entrar.
test('una persona nueva entra con la clave temporal y pone la suya', async ({ browser }) => {
  const usuario = `e2e.${String(Date.now()).slice(-8)}`
  const admin = await entrar(browser, 'admin.ti')
  await admin.goto('/admin/personas')
  await admin.getByRole('button', { name: 'nueva persona' }).click()
  await admin.locator('#persona-usuario').fill(usuario)
  await admin.locator('#persona-nombre').fill('Persona de prueba')
  await admin.locator('#persona-iniciales').fill('PP')
  await admin.locator('#persona-rol').selectOption('Operario')
  await admin.locator('#persona-base').selectOption('Soldadura')
  await admin.getByRole('button', { name: 'crear y ver la clave temporal' }).click()
  const temporal = (await admin.locator('[data-clave]').textContent())!.trim()
  expect(temporal).toHaveLength(12)

  try {
    const contexto = await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true })
    const persona = await contexto.newPage()
    await persona.goto('/')
    await persona.locator('#usuario').fill(usuario)
    await persona.locator('#contrasena').fill(temporal)
    await persona.locator('button[type=submit]').click()
    await expect(persona.getByRole('heading', { name: 'ponga su propia contraseña' })).toBeVisible()

    await persona.locator('#clave-actual').fill(temporal)
    await persona.locator('#clave-nueva').fill(`${CLAVE}x`)
    await persona.locator('#clave-repetida').fill(`${CLAVE}x`)
    await persona.getByRole('button', { name: 'guardar y entrar' }).click()
    await expect(persona.getByRole('heading', { name: '¿ve un problema?' })).toBeVisible()
  } finally {
    const cliente = await api('admin.ti')
    await cliente.post(`/api/admin/usuarios/${usuario}/desactivar`, { data: { eventoId: nuevoEvento() } })
  }
})

// El chip se graba desde la app de Android (la web no puede escribir NFC); en la web, administración ve
// qué tarjetas ya tienen su chip registrado.
test('administración ve los chips registrados y la web avisa que se graban desde Android', async ({ browser }) => {
  const chip = `04${Date.now().toString(16).toUpperCase().padStart(12, '0').slice(-12)}`
  const cliente = await api('admin.ti')
  const r = await cliente.post('/api/admin/tarjetas/T-0799/chip', { data: { eventoId: nuevoEvento(), chip } })
  expect(r.ok(), await r.text()).toBeTruthy()

  const admin = await entrar(browser, 'admin.ti')
  await admin.getByRole('link', { name: 'tarjetas', exact: true }).click()
  await expect(admin).toHaveURL(/\/admin\/tarjetas$/)
  await expect(admin.getByRole('heading', { name: 'programar tarjetas' })).toBeVisible()
  await expect(admin.getByText('Para grabar el chip, abra esta pantalla en la app de Android.')).toBeVisible()
  await expect(admin.getByText(chip, { exact: true })).toBeVisible()
})
