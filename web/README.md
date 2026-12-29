# Yuzuy Web App (`app.getyuzuy.com`)

React + TypeScript + Vite SPA for Yuzuy, deployed as Cloudflare Workers static assets.

## Commands (from `web/`)

```bash
npm install
npm run dev      # local dev server at http://localhost:5173 (demo mode by default)
npm run check    # TypeScript type-check
npm run test     # Vitest unit & component tests
npm run build    # outputs dist/
npm run deploy   # vite build && wrangler deploy
```

## Configuration

Copy `.env.example` to `.env.local` (gitignored).
- Set `VITE_DEMO=true` for in-memory demo data shaped like the API responses.
- Set `VITE_DEMO=false` and fill `VITE_API_BASE_URL` + `VITE_ENTRA_*` values from `infra/scripts/bootstrap-entra-apps.sh` to authenticate against Microsoft Entra External ID.

## Continuous deployment

`.github/workflows/web.yml` runs type-check, tests, and build on every PR touching `web/`, and deploys to `app.getyuzuy.com` on `main` when the `APP_URL` repository variable is set.
