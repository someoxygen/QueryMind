# Deploying the public demo (Northflank + Neon + Cloudflare Pages)

| Part | Service | Idle behaviour |
|---|---|---|
| API (`Dockerfile`) | Northflank Sandbox, one service | Always on, no cold start |
| PostgreSQL 17 + pgvector | Neon Free | Compute suspends after 5 idle minutes and resumes on the next query in a few hundred milliseconds |
| Vue frontend | Cloudflare Pages Free | Static, always on |

Recheck each provider's free-plan terms before provisioning (see FREE_TIER_SETUP.md). Northflank asks for a payment method to verify the account; keep the service inside the Sandbox allowance and do not enable paid resources.

The API sends no database queries while idle: the embedding worker is woken by `POST /jobs/index` and otherwise checks its queue only at startup and every six hours, and Npgsql closes pooled connections after 60 idle seconds (`Connection Idle Lifetime=60`). This lets Neon suspend; an always-active 0.25 CU compute would need about 186 CU-hours a month against the 100 included.

## 1. Neon

1. Create a project on Neon Free with PostgreSQL 17 (the version used locally and in CI), in the region nearest the Northflank region (for example AWS Frankfurt with Northflank Europe).
2. Copy the owner connection string with connection pooling off (direct endpoint).
3. After `scripts/setup.ps1` has run once (it installs `pg` into `.local`), run from the repository root:

   ```powershell
   $env:NEON_OWNER_URL = '<owner connection string>'
   node scripts/neon-setup.cjs
   Remove-Item Env:NEON_OWNER_URL
   ```

   The script creates the LOGIN roles `qm_app`, `qm_reader` and `qm_writer` with SQL (so they are not members of `neon_superuser`), the databases `querymind_app` (owned by `qm_app`) and `querymind_demo`, pgvector and the commerce demo, applies the EF migrations and `vector.sql` as `qm_app`, and writes the three runtime connection strings to `.local/neon.env`. Passwords live in `.local/neon.json` and are reused on later runs; run the script again after adding migrations. The owner credential is never written to a runtime connection string.

## 2. Northflank

1. Create a project in a region near the Neon project, then a **combined service** from the GitHub repository, branch `master`, build type Dockerfile (`/Dockerfile`, context `/`). Pushes to `master` rebuild and redeploy.
2. Resources: the smallest plan with 512 MB memory, one instance. Port 8080, HTTP, public. Health check: HTTP `GET /health` on 8080.
3. Add these as runtime variables (mark the connection strings and keys as secret):

   | Variable | Value |
   |---|---|
   | `APP_DATABASE_CONNECTION_STRING`, `DEMO_DATABASE_CONNECTION_STRING`, `DEMO_WRITER_DATABASE_CONNECTION_STRING` | From `.local/neon.env` |
   | `FRONTEND_ORIGIN` | The Pages origin, exactly as Cloudflare shows it, for example `https://<project>.pages.dev` (no trailing slash). Cloudflare adds a suffix when the name is taken |
   | `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, so rate limits use the client address from `X-Forwarded-For` instead of the load balancer's |
   | `ADMIN_USER_ID` | Set after registering the administrator account |
   | AI variables | As in `.env.example`; blank keys keep providers offline. Keep `AI_MAX_USER_REQUESTS_PER_DAY` and `AI_MAX_GLOBAL_REQUESTS_PER_DAY` low on a public site |
   | `ENABLE_CUSTOM_DATABASE_CONNECTIONS` | `false` unless users should connect their own databases; then also `DATA_ENCRYPTION_KEY` (32 random bytes, base64) and `CUSTOM_DATABASE_ALLOW_PRIVATE_HOSTS=false` |

4. Note the public URL Northflank assigns (it ends in `.code.run`) and check `/health`.

Bearer tokens are protected with keys kept in the container, so a redeploy signs users out.

## 3. Cloudflare Pages

1. Create a Pages project from the GitHub repository: production branch `master`, root directory `frontend`, build command `npm ci && npm run build`, output directory `dist`. `frontend/.node-version` selects Node 24.
2. Build variable `VITE_API_ORIGIN` = the Northflank URL (no trailing slash). The value is compiled into the bundle; redeploy after changing it.
3. Put the final `https://<project>.pages.dev` origin into Northflank's `FRONTEND_ORIGIN`.

## 4. Checks

Open `/health` and `/api/v1/overview` on the API, register two users, run the isolation and read-only checks, and look at Neon's compute graph after ten idle minutes to confirm the compute suspended. Check Neon CU-hours and Northflank usage after the first week.

## Local containers

For local Linux containers set QM_OWNER_PASSWORD, QM_APP_PASSWORD, QM_READER_PASSWORD and QM_WRITER_PASSWORD to independent random hexadecimal secrets in .env. Run `docker compose up -d postgres`. Set APP_DATABASE_CONNECTION_STRING for the local shell using the qm_app login at localhost:55433, then run `dotnet tool run dotnet-ef database update --project src/QueryMind.Api` and apply vector.sql using psql. Run `docker compose up -d api`, then run Vite locally. The initialization SQL runs on first volume creation.

User databases: set ENABLE_CUSTOM_DATABASE_CONNECTIONS=true and DATA_ENCRYPTION_KEY to 32 random bytes in base64 (for example `node -e "console.log(require('crypto').randomBytes(32).toString('base64'))"`) to let users connect their own PostgreSQL databases. Keep CUSTOM_DATABASE_ALLOW_PRIVATE_HOSTS=false on a hosted instance so connections cannot reach loopback, private networks or metadata services. Changing DATA_ENCRYPTION_KEY makes stored logins unreadable; users must connect again.

`render.yaml` remains for a Render Free deployment, which spins down after 15 idle minutes.
