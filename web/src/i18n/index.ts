import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import catEn from './catalogo.en.json'
import catFr from './catalogo.fr.json'
import catKo from './catalogo.ko.json'
import catPt from './catalogo.pt.json'
import en from './en.json'
import es from './es.json'
import fr from './fr.json'
import ko from './ko.json'
import pt from './pt.json'

// El idioma sale del perfil de la persona y se elige al entrar. Los códigos (LDER 2B, T-0457) no se traducen.
export const IDIOMAS = [
  { id: 'es', etiqueta: 'Español' },
  { id: 'pt', etiqueta: 'Português' },
  { id: 'ko', etiqueta: '한국어' },
  { id: 'en', etiqueta: 'English' },
  { id: 'fr', etiqueta: 'Français' },
] as const

export type Idioma = (typeof IDIOMAS)[number]['id']

// Dos espacios de nombres: «t» para los textos de la app y «cat» para los catálogos de la planta, que se guardan
// en español en la base (problemas, sistemas, anomalías) y se traducen solo al mostrarlos. En español «cat» va vacío.
void i18n.use(initReactI18next).init({
  resources: {
    es: { t: es, cat: {} },
    pt: { t: pt, cat: catPt },
    ko: { t: ko, cat: catKo },
    en: { t: en, cat: catEn },
    fr: { t: fr, cat: catFr },
  },
  defaultNS: 't',
  ns: ['t', 'cat'],
  lng: 'es',
  fallbackLng: 'es',
  interpolation: { escapeValue: false },
  returnNull: false,
})

export function cambiarIdioma(idioma: string) {
  void i18n.changeLanguage(idioma)
  document.documentElement.lang = idioma
}

export default i18n
