import { defineConfig } from '@playwright/test'

// Pruebas de punta a punta contra la API real con los datos del sembrador.
// Usa el Edge instalado en el equipo: no hace falta descargar navegadores.
// Antes de correrlas: sembrar la base y compilar la web (npm run build deja la app en wwwroot).
export default defineConfig({
  testDir: 'e2e',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 10_000 },
  reporter: [['list']],
  use: {
    baseURL: process.env.URL_PRUEBAS ?? 'http://localhost:5080',
    channel: 'msedge',
    headless: true,
    locale: 'es-CO',
    timezoneId: 'America/Bogota',
    trace: 'retain-on-failure',
  },
  webServer: {
    command: 'dotnet run --project ../src/Etiqueta.Api',
    url: 'http://localhost:5080/salud',
    reuseExistingServer: true,
    timeout: 180_000,
  },
})
