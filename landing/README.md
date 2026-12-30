# Yuzuy Landing (`getyuzuy.com`)

Static landing page and Google Play legal pages (`/privacy`, `/delete-account`,
`/terms`) built with Astro and deployed as Cloudflare Workers static assets.

## Languages

Spanish lives at the root (`src/pages/*.astro`) and English under `/en/`
(`src/pages/en/*.astro`); the shared header, footer and switcher strings are in
`src/i18n/ui.ts`, and the home page copy for both languages is in
`src/i18n/home.ts`. A first visit follows the browser language and the
switcher's choice is remembered. Every text change goes into both
languages; for the legal pages the Spanish text prevails.

## Commands (from `landing/`)

```bash
npm install
npm run dev      # local preview at http://localhost:4321
npm run check    # Astro + TypeScript check
npm run build    # outputs dist/
npm run deploy   # astro build && wrangler deploy (manual fallback, needs `wrangler login`)
```

## Guides

Search-oriented pages (comparisons, how-tos) use `src/layouts/GuideLayout.astro`, with one file per language and a URL
written in that language. Their paths, titles and summaries are in `src/i18n/guides.ts`, which feeds the home page, the
footer and the links between guides. When a guide mentions another product, check its own site and move the `updated`
date.

## Search engines and social previews

- `public/robots.txt` lets every crawler in and points to the sitemap Astro generates. Having our own file also
  replaces the one Cloudflare serves when a site has none.
- `src/i18n/home.ts` feeds the home page, its schema.org data (JSON-LD) and `/llms.txt`, the plain summary for AI
  assistants. Keep its limits true to `FreePlanLimits.cs`, and `cliInstall` on the latest CLI release.
- Internal links end in `/`, the URL Cloudflare serves without a redirect.
- `public/og-es.png` and `public/og-en.png` are the previews shown when a link is shared. Their sources are in `og/`;
  export them again at 1200×630, with the site fonts, after a change: social networks don't render SVG.

## Continuous deployment

`.github/workflows/landing.yml` runs `astro check` + build on every PR that touches
`landing/`, and deploys to Cloudflare Workers (`getyuzuy.com`, `www.getyuzuy.com`)
when those changes are merged into `main` (or on a manual run).

Deploys only run while the repo has the `SITE_URL` Actions variable
(`https://getyuzuy.com`); delete it to pause them. Required Actions secrets:

- `CLOUDFLARE_API_TOKEN`: API token with *Workers Scripts: Edit* (account) and
  *Workers Routes: Edit* (zone `getyuzuy.com`).
- `CLOUDFLARE_ACCOUNT_ID`: Cloudflare account ID.
