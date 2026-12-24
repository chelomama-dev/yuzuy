import type { Lang } from './ui';

interface Guide {
  /** Written in each language, so each URL matches what people search for. */
  paths: Record<Lang, string>;
  title: Record<Lang, string>;
  summary: Record<Lang, string>;
}

/** Guides linked from the home page, the footer and each other. */
export const guides = {
  uptimerobot: {
    paths: { es: '/alternativa-uptimerobot', en: '/uptimerobot-alternative' },
    title: { es: 'Alternativa open source a UptimeRobot', en: 'Open source UptimeRobot alternative' },
    summary: {
      es: 'Qué incluye gratis cada uno, y en qué casos te conviene más UptimeRobot.',
      en: 'What each one includes for free, and when UptimeRobot is the better choice.',
    },
  },
  ssl: {
    paths: { es: '/monitorizar-certificados-ssl', en: '/ssl-certificate-monitoring' },
    title: { es: 'Monitorizar certificados SSL', en: 'SSL certificate monitoring' },
    summary: {
      es: 'Cómo ver cuándo caduca un certificado y enterarte antes que tus usuarios.',
      en: 'How to check when a certificate expires, and find out before your users do.',
    },
  },
  hiddenErrors: {
    paths: { es: '/api-devuelve-200-con-error', en: '/api-returns-200-with-error' },
    title: { es: 'APIs que devuelven 200 OK con un error', en: 'APIs that return 200 OK with an error' },
    summary: {
      es: 'Por qué un monitor básico no los ve, y qué comprobar en la respuesta.',
      en: 'Why a basic monitor misses them, and what to check in the response.',
    },
  },
} satisfies Record<string, Guide>;

export type GuideId = keyof typeof guides;
export const guideIds = Object.keys(guides) as GuideId[];
