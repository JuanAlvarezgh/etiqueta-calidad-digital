import { expect, test, type Page } from '@playwright/test'
import { api, CLAVE, entrar, escanear, tarjetaLibre } from './ayudas.ts'

// El recorrido de la demostración, con cada persona en su pantalla: la tarjeta se cuelga en base rodante,
// el carro pasa por Soldadura (con un defecto que se recupera y se valida), Pintura, Ensamble, los controles
// finales en serie y MADC; el pagador certifica, la tarjeta vuelve al buzón y garantía encuentra la hoja íntegra.
test('un carro de base rodante a garantía', async ({ browser }) => {
  test.setTimeout(240_000)

  // ---------------------------------------------------------------- Base rodante
  const preparador = await entrar(browser, 'atorres')
  const tarjeta = await tarjetaLibre(preparador.request)
  await preparador.goto(`/t/${tarjeta}`)
  await preparador.getByRole('button', { name: `asignar ${tarjeta} al siguiente carro` }).click()
  const asignacion = preparador.locator('.caja-ok').getByText(new RegExp(`^${tarjeta} → cabina \\d+$`))
  await expect(asignacion).toBeVisible()
  const cabina = (await asignacion.textContent())!.match(/cabina (\d+)/)![1]

  // ---------------------------------------------------------------- Soldadura: defecto con sus dos sellos
  const soldadura = await entrar(browser, 'mcastro')
  await abrirCarro(soldadura, 'inspector', tarjeta, cabina)
  await soldadura.getByRole('button', { name: 'registrar defecto' }).click()
  await soldadura.getByRole('button', { name: /^LDER · / }).click()
  await soldadura.getByRole('button', { name: 'proyección de soldadura', exact: true }).click()
  await soldadura.getByRole('button', { name: '2B', exact: true }).click()
  await soldadura.getByRole('button', { name: 'registrar defecto' }).click()
  await expect(soldadura).toHaveURL(new RegExp(`/inspector/carro/${cabina}$`))
  // El destello verde repite el texto unos instantes: se mira dentro de la pantalla.
  await expect(soldadura.locator('main').getByText('LDER 2B · proyección de soldadura')).toBeVisible()

  const recuperador = await entrar(browser, 'rgomez', { celular: true })
  await abrirCarro(recuperador, 'recuperador', tarjeta, cabina)
  await recuperador.getByRole('button', { name: 'recuperado: poner mi sello' }).click()
  await expect(recuperador.locator('main').getByText(/^Sellado por R\. Gómez/)).toBeVisible()

  // El tiempo real avisa al inspector; la pantalla se actualiza sola.
  await soldadura.getByRole('button', { name: 'OK · sellar' }).click()
  await expect(soldadura.locator('main').getByText('OK MC', { exact: true })).toBeVisible()
  await darVoBo(soldadura, 'soldadura', 'M. Castro')

  // ---------------------------------------------------------------- Pintura: la tarjeta vuelve del stock
  const pintura = await entrar(browser, 'etorres')
  await abrirCarro(pintura, 'inspector', tarjeta, cabina)
  await pintura.getByRole('button', { name: 'coincide', exact: true }).click()
  await expect(pintura.locator('main').getByText('Tarjeta confirmada')).toBeVisible()
  await darVoBo(pintura, 'pintura', 'E. Torres')

  // ---------------------------------------------------------------- Ensamble: motor, llaves y Vo. Bo.
  const control = await entrar(browser, 'dmesa')
  await enElPuesto(control, 'Motor', tarjeta, async () => {
    await control.getByRole('button', { name: 'simular lectura' }).click()
    await control.getByRole('button', { name: 'registrar', exact: true }).click()
  })
  await enElPuesto(control, 'Llaves', tarjeta, async () => {
    for (const boton of await control.getByRole('button', { name: 'simular lectura' }).all()) await boton.click()
    await control.getByRole('button', { name: 'registrar', exact: true }).click()
  })
  const ensamble = await entrar(browser, 'lmunoz')
  await abrirCarro(ensamble, 'inspector', tarjeta, cabina)
  await darVoBo(ensamble, 'ensamble', 'L. Muñoz')

  // ---------------------------------------------------------------- Controles finales en serie
  for (const puesto of ['Pev', 'Alineacion', 'Rodaje']) {
    await enElPuesto(control, puesto, tarjeta, () => control.getByRole('button', { name: 'confirmar OK' }).click())
  }
  for (const puesto of ['Pista', 'Guaje', 'Pesd']) {
    await enElPuesto(control, puesto, tarjeta, async () => {
      await control.getByRole('button', { name: 'OK', exact: true }).click()
      await control.getByRole('button', { name: 'dar Vo. Bo.', exact: true }).click()
    })
  }
  await enElPuesto(control, 'Vigilancia', tarjeta, async () => {
    for (const boton of await control.getByRole('button', { name: 'OK', exact: true }).all()) await boton.click()
    await control.getByRole('button', { name: 'registrar', exact: true }).click()
  })

  // ---------------------------------------------------------------- MADC y pagador final
  const madc = await entrar(browser, 'parango')
  await abrirCarro(madc, 'inspector', tarjeta, cabina)
  await darVoBo(madc, 'MADC', 'P. Arango')

  const pagador = await entrar(browser, 'svelez')
  await pagador.goto(`/pagador/carro/${cabina}`)
  for (const chequeo of ['batería totalmente cargada y bornes apretados', 'presencia de las 2 llaves',
    'encendedor, radio y documentos de bordo', 'aspecto general sin manchas, rayas ni golpes']) {
    await pagador.getByRole('button', { name: chequeo }).click()
  }
  await pagador.getByRole('button', { name: 'certificar: puede ser entregado' }).click()
  await pagador.getByLabel('contraseña').fill(CLAVE)
  await pagador.getByRole('button', { name: 'firmar y certificar' }).click()
  await expect(pagador.locator('main').getByText(`cabina ${cabina} certificada y notificada`)).toBeVisible()
  await expect(pagador.getByText(`Tarjeta ${tarjeta} liberada.`)).toBeVisible()

  // La tarjeta vuelve al buzón: sirve para el siguiente carro.
  const supervisor = await api('supervision.turno')
  expect((await (await supervisor.get(`/api/tarjetas/${tarjeta}`)).json()).estado).toBe('Libre')

  // ---------------------------------------------------------------- Garantía: la hoja firmada, íntegra
  const garantia = await entrar(browser, 'cmejia')
  await garantia.goto(`/garantia?q=${cabina}`)
  await garantia.getByRole('button', { name: new RegExp(`cabina ${cabina}`) }).click()
  await expect(garantia.getByText('Registro íntegro:')).toBeVisible()
  await expect(garantia.getByText(/proyección de soldadura en LDER 2B .* recuperado por R\. Gómez \(R-S1\) y validado por M\. Castro \(OK MC\)/)).toBeVisible()
  await garantia.goto(`/garantia/hoja/${cabina}?vista=1`)
  await expect(garantia.getByText('etiqueta de garantía de calidad · frente')).toBeVisible()
})

async function abrirCarro(pagina: Page, rol: 'inspector' | 'recuperador', tarjeta: string, cabina: string) {
  await pagina.goto(`/${rol}/escanear`)
  await escanear(pagina, tarjeta)
  await expect(pagina).toHaveURL(new RegExp(`/${rol}/carro/${cabina}$`))
}

async function darVoBo(pagina: Page, base: string, quien: string) {
  await pagina.getByRole('button', { name: `dar Vo. Bo. de ${base}` }).click()
  await expect(pagina.locator('main').getByText(new RegExp(`^Vo\\. Bo\\. ${base} · ${quien.replace('.', '\\.')}`))).toBeVisible()
}

// Cada control final es un puesto distinto: se elige el puesto, se escanea el carro que llegó y se registra.
async function enElPuesto(pagina: Page, puesto: string, tarjeta: string, registrar: () => Promise<unknown>) {
  await pagina.goto(`/controles/${puesto}`)
  await escanear(pagina, tarjeta)
  await expect(pagina.getByRole('button', { name: 'otro carro' })).toBeVisible()
  await registrar()
  await expect(pagina.locator('main').getByText('Escanee la tarjeta del carro que llegó al puesto.')).toBeVisible()
}
