/**
 * The landing is in Spanish at the root (the URLs Google Play and the app already link to) and in English under
 * /en/ (ADR 0010). Visitors land on their browser's language; the switcher stores an explicit choice.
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
    ogImageAlt: 'Yuzuy: monitorización de APIs más allá del 200 OK',
    skipToContent: 'Ir al contenido principal',
    mainNav: 'Navegación principal',
    nav: {
      features: 'Capacidades',
      security: 'Seguridad',
      privacy: 'Privacidad',
      deleteAccount: 'Eliminar cuenta',
      openWebApp: 'Abrir app web',
    },
    featuresAnchor: 'capacidades',
    securityAnchor: 'seguridad',
    contentAnchor: 'contenido',
    switchLabel: 'English',
    switchTitle: 'Read this page in English',
    guides: 'Guías',
    footerTagline: 'Monitorización de APIs y servicios',
    footer: {
      privacy: 'Política de privacidad',
      terms: 'Términos de servicio',
      deleteAccount: 'Eliminar cuenta',
    },
  },
  en: {
    htmlLang: 'en',
    ogLocale: 'en_US',
    ogImageAlt: 'Yuzuy: API monitoring beyond 200 OK',
    skipToContent: 'Skip to main content',
    mainNav: 'Main navigation',
    nav: {
      features: 'Features',
      security: 'Security',
      privacy: 'Privacy',
      deleteAccount: 'Delete account',
      openWebApp: 'Open web app',
    },
    featuresAnchor: 'features',
    securityAnchor: 'security',
    contentAnchor: 'content',
    switchLabel: 'Español',
    switchTitle: 'Leer esta página en español',
    guides: 'Guides',
    footerTagline: 'API and service monitoring',
    footer: {
      privacy: 'Privacy policy',
      terms: 'Terms of service',
      deleteAccount: 'Delete account',
    },
  },
} as const;
