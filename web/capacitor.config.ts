import type { CapacitorConfig } from '@capacitor/cli'

// La app instalada de Android y iPhone: la misma interfaz de la web, empaquetada con acceso al NFC,
// la vibración y la pantalla siempre encendida. La interfaz viaja dentro de la app y habla con el
// servidor de la planta (VITE_SERVIDOR al compilar, o el que configure TI desde el ingreso).
const config: CapacitorConfig = {
  appId: 'com.etiquetacalidad.app',
  appName: 'Etiqueta',
  webDir: '../src/Etiqueta.Api/wwwroot',
  android: {
    allowMixedContent: false,
  },
  plugins: {
    SplashScreen: { launchAutoHide: false, backgroundColor: '#ffffff', showSpinner: false },
    StatusBar: { style: 'LIGHT', backgroundColor: '#ffffff', overlaysWebView: false },
  },
}

export default config
