// @ts-check
import { createHash } from 'node:crypto';
import { readdir, readFile, rename, rmdir, writeFile } from 'node:fs/promises';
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

/**
 * Writes the security headers Cloudflare serves with every page. The Content-Security-Policy lists the hash of each
 * inline script of the build, so an injected one doesn't run.
 */
const securityHeaders = {
  name: 'yuzuy-security-headers',
  hooks: {
    /** @param {{ dir: URL }} options */
    'astro:build:done': async ({ dir }) => {
      const hashes = new Set();
      for (const file of await readdir(dir, { recursive: true })) {
        if (!file.endsWith('.html')) continue;
        const html = await readFile(new URL(file, dir), 'utf8');
        for (const [, attributes, script] of html.matchAll(/<script\b([^>]*)>([\s\S]*?)<\/script[^>]*>/gi)) {
          // Structured data is never executed, so the policy doesn't apply to it.
          if (/\ssrc\s*=|application\/ld\+json/i.test(attributes)) continue;
          hashes.add(`'sha256-${createHash('sha256').update(script).digest('base64')}'`);
        }
      }
      const csp = [
        "default-src 'none'",
        `script-src 'self' ${[...hashes].sort().join(' ')}`,
        "style-src 'self'",
        "img-src 'self' data:",
        "font-src 'self' data:",
        "form-action 'none'",
        "frame-ancestors 'none'",
        "base-uri 'none'",
      ].join('; ');
      const lines = [
        '/*',
        `  Content-Security-Policy: ${csp}`,
        '  Strict-Transport-Security: max-age=31536000',
        '  X-Content-Type-Options: nosniff',
        '  X-Frame-Options: DENY',
        '  Referrer-Policy: strict-origin-when-cross-origin',
        '  Permissions-Policy: camera=(), geolocation=(), microphone=(), payment=(), usb=()',
      ];
      // Cloudflare ignores longer lines, which would silently drop the policy.
      const tooLong = lines.find((line) => line.length > 2000);
      if (tooLong) throw new Error(`_headers line over 2000 characters: ${tooLong.slice(0, 60)}...`);
      await writeFile(new URL('_headers', dir), `${lines.join('\n')}\n`);
    },
  },
};

export default defineConfig({
  site: process.env.SITE_URL || 'https://getyuzuy.com',
  // Spanish at the root, English under /en/ (ADR 0010); the sitemap links each page to its translation.
  integrations: [
    sitemap({
      i18n: { defaultLocale: 'es', locales: { es: 'es', en: 'en' } },
      filter: (page) => !page.includes('/404'),
    }),
    englishNotFoundPage,
    securityHeaders,
  ],
});
