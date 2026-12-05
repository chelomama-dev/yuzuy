# Yuzuy Landing (`getyuzuy.com`)

Static landing page and Google Play legal pages (`/privacy`, `/delete-account`,
`/terms`) built with Astro and deployed as Cloudflare Workers static assets.

## Commands (from `landing/`)

```bash
npm install
npm run dev      # local preview at http://localhost:4321
npm run check    # Astro + TypeScript check
npm run build    # outputs dist/
npm run deploy   # astro build && wrangler deploy (manual fallback, needs `wrangler login`)
```

## Continuous deployment

`.github/workflows/landing.yml` runs `astro check` + build on every PR that touches
`landing/`, and deploys to Cloudflare Workers (`getyuzuy.com`, `www.getyuzuy.com`)
when those changes are merged into `main` (or on a manual run).

Deploys only run while the repo has the `SITE_URL` Actions variable
(`https://getyuzuy.com`); delete it to pause them. Required Actions secrets:

- `CLOUDFLARE_API_TOKEN`: API token with *Workers Scripts: Edit* (account) and
  *Workers Routes: Edit* (zone `getyuzuy.com`).
- `CLOUDFLARE_ACCOUNT_ID`: Cloudflare account ID.
