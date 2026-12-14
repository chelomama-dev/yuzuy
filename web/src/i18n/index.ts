import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import { en } from './en';
import { es } from './es';

/** The languages Yuzuy is translated to (ADR 0010). */
export type Language = 'en' | 'es';

export const LANGUAGES: Language[] = ['en', 'es'];

/** Local copy of the profile language, so the first frame (and the sign-in page) is already right. */
export const LANGUAGE_STORAGE_KEY = 'yuzuy.language';

export function isLanguage(value: unknown): value is Language {
  return value === 'en' || value === 'es';
}

/** Spanish when the browser prefers Spanish, English for anything else. */
export function deviceLanguage(): Language {
  const preferred = navigator.languages?.length ? navigator.languages[0] : navigator.language;
  return preferred?.toLowerCase().startsWith('es') ? 'es' : 'en';
}

export function readStoredLanguage(): Language | null {
  try {
    const stored = window.localStorage.getItem(LANGUAGE_STORAGE_KEY);
    return isLanguage(stored) ? stored : null;
  } catch {
    return null;
  }
}

export function currentLanguage(): Language {
  return isLanguage(i18n.language) ? i18n.language : 'en';
}

/** Switches the UI language and remembers it on this device. */
export async function setLanguage(language: Language): Promise<void> {
  try {
    window.localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
  } catch {
    // Storage can be blocked (private mode); the choice still applies for this session.
  }
  if (i18n.language !== language) {
    await i18n.changeLanguage(language);
  }
}

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, es: { translation: es } },
  lng: readStoredLanguage() ?? deviceLanguage(),
  fallbackLng: 'en',
  supportedLngs: LANGUAGES,
  interpolation: { escapeValue: false },
  initAsync: false,
});

function syncDocumentLanguage(language: string) {
  document.documentElement.lang = language;
}

syncDocumentLanguage(i18n.language);
i18n.on('languageChanged', syncDocumentLanguage);

export default i18n;
