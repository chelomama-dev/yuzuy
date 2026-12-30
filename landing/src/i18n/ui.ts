/**
 * The landing is in Spanish at the root (the URLs Google Play and the app already link to) and in English under
 * /en/. Visitors land on their browser's language; the switcher stores an explicit choice.
 */
export type Lang = 'es' | 'en';

export const LANGS: Lang[] = ['es', 'en'];

/** Same key as the web app, so a choice made in one place reads the same in the other (different origins, though). */
export const LANGUAGE_STORAGE_KEY = 'yuzuy.language';

/** A path without the language: the same in both, or one per language. */
export type PagePath = string | Record<Lang, string>;

/**
 * `/privacy` → `/privacy/` (es) or `/en/privacy/` (en). Paths are written once, without the language. The final
 * slash matters: Cloudflare redirects to it, and canonical URLs must not point at a redirect.
 */
export function localizedPath(lang: Lang, path: PagePath): string {
  const own = typeof path === 'string' ? path : path[lang];
  const withSlash = own.endsWith('/') ? own : `${own}/`;
  return lang === 'es' ? withSlash : `/en${withSlash}`;
}

export const ui = {
  es: {
    htmlLang: 'es',
    ogLocale: 'es_ES',
    ogImageAlt: 'Las dos dicen 200 OK. Una está rota. Yuzuy, monitorización de APIs y webs',
    skipToContent: 'Ir al contenido principal',
    mainNav: 'Navegación principal',
    menu: 'Menú',
    nav: { detects: 'Qué detecta', terminal: 'Terminal', plan: 'Gratis', faq: 'Preguntas', openWebApp: 'Abrir Yuzuy' },
    // The first two are linked from outside: keep them.
    anchors: { detects: 'capacidades', security: 'seguridad', terminal: 'terminal', plan: 'plan', faq: 'preguntas' },
    contentAnchor: 'contenido',
    switchLabel: 'English',
    switchTitle: 'Read this page in English',
    guides: 'Guías',
    footerTagline: 'Monitorización de APIs y webs',
    footer: {
      privacy: 'Política de privacidad',
      terms: 'Términos de servicio',
      deleteAccount: 'Eliminar cuenta',
    },
  },
  en: {
    htmlLang: 'en',
    ogLocale: 'en_US',
    ogImageAlt: 'Both say 200 OK. One is broken. Yuzuy, API and website monitoring',
    skipToContent: 'Skip to main content',
    mainNav: 'Main navigation',
    menu: 'Menu',
    nav: { detects: 'What it catches', terminal: 'Terminal', plan: 'Free plan', faq: 'FAQ', openWebApp: 'Open Yuzuy' },
    anchors: { detects: 'features', security: 'security', terminal: 'terminal', plan: 'plan', faq: 'faq' },
    contentAnchor: 'content',
    switchLabel: 'Español',
    switchTitle: 'Leer esta página en español',
    guides: 'Guides',
    footerTagline: 'API and website monitoring',
    footer: {
      privacy: 'Privacy policy',
      terms: 'Terms of service',
      deleteAccount: 'Delete account',
    },
  },
} as const;
