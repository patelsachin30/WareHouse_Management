# GrainStock Pro — Free-Tier Deployment Guide

This guide deploys **GrainStock Pro** (Angular 22 + ASP.NET Core Web API + PostgreSQL) using **free-tier cloud services** with zero hardcoded secrets.

---

## Recommended Free-Tier Stack

| Component | Recommended Free Host | Free-Tier Notes |
|---|---|---|
| **PostgreSQL 15/16** | **Neon** (`neon.tech`) or **Supabase** (`supabase.com`) | Managed PostgreSQL with SSL, free starter storage & pooled connections |
| **Backend API (.NET 9 Docker)** | **Render** (`render.com`) or **Koyeb** / **Fly.io** | Builds directly from `Backend/Dockerfile` (free web service sleeps when idle) |
| **Frontend (Angular SPA)** | **Cloudflare Pages**, **Vercel**, or **Netlify** | Unlimited static bandwidth, global CDN, automatic HTTPS |

---

## Step 1: Provision Free-Tier PostgreSQL (Neon / Supabase)

1. Create a free PostgreSQL database named `grainstock_pro`.
2. Copy the connection details (`Host`, `Port`, `Database`, `Username`, `Password`).
3. Run all schema migrations (`001` through `009`) in order:
   ```bash
   psql "postgresql://USER:PASSWORD@HOST:5432/grainstock_pro?sslmode=require" \
     -v ON_ERROR_STOP=1 -f Database/run_all.sql
   ```
   > **Production Tip:** Do **not** run `005_seed_dev_data.sql` in production. Instead, run scripts `001`, `002`, `003`, `004`, `006`, `007`, `008`, `009`, then create your first real organization and admin user with a strong BCrypt hash.
4. Confirm all **28 tables** exist (`24` core + `Warehouse_Receipt_Audit` + `Billing_Rate_Config` + `Billing_Audit_Log` + `Stack_Transfer`).

---

## Step 2: Deploy Backend API (Render / Koyeb Docker)

1. Push this repository to GitHub (private or public).
2. Create a new **Web Service** using Docker:
   - **Root Directory:** `Backend`
   - **Dockerfile Path:** `Dockerfile`
   - **Port:** `8080`
3. Configure **Environment Variables** in your hosting dashboard (never commit these to Git!):
   ```env
   ASPNETCORE_ENVIRONMENT=Production
   ASPNETCORE_URLS=http://+:8080
   ConnectionStrings__DefaultConnection=Host=YOUR_PG_HOST;Port=5432;Database=grainstock_pro;Username=YOUR_USER;Password=YOUR_PASSWORD;SSL Mode=Require;Trust Server Certificate=true
   Jwt__Issuer=GrainStockPro.Api
   Jwt__Audience=GrainStockPro.Web
   Jwt__SigningKey=GENERATE_A_RANDOM_SECRET_AT_LEAST_32_CHARACTERS_LONG
   Jwt__AccessTokenExpirationMinutes=60
   Cors__AllowedOrigins__0=https://your-frontend-domain.pages.dev
   Swagger__Enabled=false
   ```
   > **Security Checklist:**
   > - Generate `Jwt__SigningKey` with `openssl rand -base64 48`.
   > - Set `Swagger__Enabled=false` in production (enable only temporarily during diagnostics).
   > - Review **QuestPDF** commercial licensing terms before selling SaaS subscriptions above QuestPDF's free Community revenue threshold.
4. Verify deployment:
   - `GET https://your-api-url/api/health` → `200 OK`
   - `GET https://your-api-url/api/health/db` → `200 OK`

---

## Step 3: Deploy Angular Frontend (Cloudflare Pages / Netlify / Vercel)

1. Update [environment.ts](file:///d:/Warehouse_Management/Frontend/src/environments/environment.ts) to point to your deployed API:
   ```ts
   export const environment = {
     production: true,
     apiBaseUrl: 'https://your-api-url/api',
     appName: 'GrainStock Pro',
     version: '1.0.0'
   };
   ```
2. Configure build settings on your static host:
   - **Root Directory:** `Frontend`
   - **Build Command:** `npm run build`
   - **Output Directory:** `dist/grainstock-pro-web/browser`
3. **SPA Routing Fallback** (required so refreshing `/dashboard`, `/inward`, `/reports` works):
   - **Cloudflare Pages / Netlify:** Add `Frontend/public/_redirects` containing:
     ```
     /*    /index.html   200
     ```
   - **Vercel:** Add `Frontend/vercel.json`:
     ```json
     { "rewrites": [{ "source": "/(.*)", "destination": "/index.html" }] }
     ```
4. Add your deployed frontend URL to the Backend's `Cors__AllowedOrigins__0` environment variable and redeploy the API.

---

## Step 4: Post-Deployment Verification Checklist

- [ ] `GET /api/health` and `GET /api/health/db` return `200 OK`.
- [ ] Unauthenticated requests to `/api/dashboard/overview`, `/api/inwards`, `/api/lots`, `/api/receipts`, `/api/outwards`, `/api/billing/charges`, `/api/reports/catalog` return `401 Unauthorized`.
- [ ] Login issues JWT containing `organization_id`; cross-tenant data is isolated.
- [ ] Dashboard KPIs & Chart.js charts load real PostgreSQL metrics.
- [ ] QuestPDF generates Warehouse Receipt, Outward Note, Gate Pass, Payment Receipt, and Landscape Reports cleanly on Linux (font libraries installed in `Dockerfile`).
- [ ] Excel `.xlsx` downloads open cleanly in Excel / Google Sheets.
- [ ] Backups / PITR are enabled on your PostgreSQL provider.
