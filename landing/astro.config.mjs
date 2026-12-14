// @ts-check
import { rename, rmdir } from 'node:fs/promises';
import { defineConfig } from 'astro/config';
import sitemap from '@astrojs/sitemap';

/**
 * Cloudflare serves the nearest 404.html for a missing path, but Astro only emits 404.html at the root:
 * move en/404/index.html to en/404.html so missing /en/... pages get the English one.
 */
const englishNotFoundPage = {
  name: 'yuzuy-english-404',
  hooks: {
    /** @param {{ dir: URL }} options */
    'astro:build:done': async ({ dir }) => {
      await rename(new URL('en/404/index.html', dir), new URL('en/404.html', dir));
      await rmdir(new URL('en/404/', dir));
    },
  },
};

export default defineConfig({
  site: process.env.SITE_URL || 'https://getyuzuy.com',
  // Spanish at the root, English under /en/ (ADR 0010); the sitemap links each page to its translation.
  integrations: [
    sitemap({
      i18n: { defaultLocale: 'es', locales: { es: 'es-ES', en: 'en-US' } },
      filter: (page) => !page.includes('/404'),
    }),
    englishNotFoundPage,
  ],
});
