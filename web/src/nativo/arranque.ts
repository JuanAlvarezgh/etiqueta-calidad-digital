import { App } from '@capacitor/app'
import { KeepAwake } from '@capacitor-community/keep-awake'
import { SplashScreen } from '@capacitor/splash-screen'
import { StatusBar, Style } from '@capacitor/status-bar'
import { esNativa } from './plataforma'

// Ajustes de la app instalada. En la web no hace nada.
export function arrancarNativa() {
  if (!esNativa) return
  // Barra del sistema clara, como la app.
  void StatusBar.setStyle({ style: Style.Light }).catch(() => undefined)
  void StatusBar.setBackgroundColor({ color: '#ffffff' }).catch(() => undefined)
  // En el puesto la pantalla no se apaga mientras la app está abierta.
  void KeepAwake.keepAwake().catch(() => undefined)
  // El botón atrás de Android vuelve a la pantalla anterior; en el inicio, minimiza la app.
  void App.addListener('backButton', ({ canGoBack }) => {
    if (canGoBack) window.history.back()
    else void App.minimizeApp()
  })
  void SplashScreen.hide().catch(() => undefined)
}
