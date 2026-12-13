import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import { VitePWA } from 'vite-plugin-pwa'

export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
    VitePWA({
      registerType: 'autoUpdate',
      injectRegister: false,
      includeAssets: ['favicon.svg'],
      manifest: {
        name: 'Etiqueta de garantía digital',
        short_name: 'Etiqueta',
        lang: 'es',
        display: 'standalone',
        start_url: '/',
        theme_color: '#000000',
        background_color: '#ffffff',
        icons: [
          { src: '/icono-192.png', sizes: '192x192', type: 'image/png' },
          { src: '/icono-512.png', sizes: '512x512', type: 'image/png' },
        ],
      },
      workbox: {
        // La versión nueva toma el control apenas se instala, sin esperar a que se cierren las pestañas abiertas.
        skipWaiting: true,
        clientsClaim: true,
        navigateFallbackDenylist: [/^\/api/, /^\/hub/, /^\/openapi/, /^\/salud/, /^\/descargas\//],
      },
    }),
  ],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, './src') } },
  build: { outDir: '../src/Etiqueta.Api/wwwroot', emptyOutDir: true },
  server: {
    proxy: {
      '/api': 'http://localhost:5080',
      '/hub': { target: 'http://localhost:5080', ws: true },
      '/openapi': 'http://localhost:5080',
    },
    allowedHosts: ['.trycloudflare.com'],
  },
})
