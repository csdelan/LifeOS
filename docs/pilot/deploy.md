# Deploying LifeOS

Production is one Docker image: the React SPA served by `LifeOs.Api`, talking to
a dedicated Supabase Postgres project. Schema is applied only by `bsk migrate`
in CI — **the API never migrates on startup.**

Host: **Fly.io** (one container, `fly secrets`, Docker-native). The Dockerfile
is portable to Azure Container Apps if that becomes preferable later.

```
Browser ── HTTPS ──▶ Fly.io (LifeOs.Api + wwwroot SPA, same origin)
                         │
                         ├── JWT (Supabase Auth / Google) + ALLOWED_EMAILS
                         │
                         └── session pooler :5432 ──▶ Supabase Postgres
                              writer = BSK_WRITER_CONNECTION_STRING (bsk_writer: writes, owns nothing)
                              reader = BSK_READER_CONNECTION_STRING (bsk_reader: reads)

GitHub Actions
  PR:     test + web build + docker build (no push)
  main:   test + web build + docker build, the image kept (artifact lifeos-image)
          staging: push the image → bsk migrate → fly deploy <app>@<digest> → /health/ready
          production (required reviewer): the same, with the same image
          (production is skipped until the repo variable DEPLOY_PRODUCTION=true)
```

The image is built once per commit, by CI, and every environment deploys those bytes by
digest (code review CR90), so production runs exactly what staging ran, and a release can't
pick up a different npm or apt package than the one CI built and tested.

Same origin means no CORS in production. Bearer tokens stay on the app origin.
The browser never holds a database credential.

## Fail closed

This app serves private life data. The process **will not start** if:

- `Auth__Issuer`, `Auth__Audience`, and a signing source (`Auth__JwksUrl` and/or
  `Auth__JwtSecret`) are missing
- `ALLOWED_EMAILS` is empty
- `BSK_WRITER_CONNECTION_STRING` (or, until an environment's
  [switch](#switching-the-api-to-bsk_writer), the owner's `BSK_CONNECTION_STRING`)
  or `BSK_READER_CONNECTION_STRING` is missing outside Development
- CORS is configured with a wildcard origin
- `VITE_SUPABASE_URL` or `VITE_SUPABASE_ANON_KEY` is missing outside Development
  (public anon values, injected into the SPA at process start — never the
  service-role key)

Do not ship a pipeline that sets dummy allowlists, disables JWT validation, or
points production at the local Docker defaults. `/health` and `/health/ready`
are the only anonymous HTTP endpoints besides the static SPA. Every `/api/*`
route requires an allowlisted, verified Google account.

The API does **not** call `MigrationRunner` on startup. Staging and production
schema stay with `bsk migrate` in GitHub Actions, matching the Pilot rule that
only local DEV auto-migrates.

## Environment variables

Runtime (Fly secrets / platform env). Nested ASP.NET keys use `__`. Placeholders
only — never commit real values.

| Variable | Purpose |
|---|---|
| `BSK_WRITER_CONNECTION_STRING` | `bsk_writer` role (migration 0071), which the API writes as: it reads and writes every table but owns none, so it can't alter or drop one or switch off the append-only triggers (code review CR126). Supabase **session pooler** port **5432**, `SSL Mode=Require;Trust Server Certificate=true`. Username `bsk_writer.<project-ref>`. |
| `BSK_CONNECTION_STRING` | Owner role (`postgres.<project-ref>`, same pooler and SSL). The API writes as it only while `BSK_WRITER_CONNECTION_STRING` isn't set; after the [switch](#switching-the-api-to-bsk_writer) it isn't on Fly at all. The GitHub Environment secret of the same name is the owner's too, for `bsk migrate`. |
| `BSK_READER_CONNECTION_STRING` | `bsk_reader` role, reads. Same pooler/SSL. Username `bsk_reader.<project-ref>`. |
| `Auth__Issuer` | `https://<project-ref>.supabase.co/auth/v1` (prod project ≠ staging) |
| `Auth__Audience` | `authenticated` |
| `Auth__JwksUrl` | `https://<project-ref>.supabase.co/auth/v1/.well-known/jwks.json` |
| `Auth__JwtSecret` | Optional legacy HS256 fallback. Leave unset when JWKS works. |
| `ALLOWED_EMAILS` | Comma-separated Google accounts that may use the app |
| `VITE_SUPABASE_URL` | Public Supabase project URL, e.g. `https://<project-ref>.supabase.co`. Written into `/public-config.js` at startup so Fly dashboard deploys do not need Docker build-args. |
| `VITE_SUPABASE_ANON_KEY` | Supabase **anon** key (public by design). **Never** the service-role key. |
| `CORS_ALLOWED_ORIGINS` | Only if the SPA is *not* same-origin. Omit in production. |
| `PORT` | Listen port. Fly sets this; the API honors it. Container default is `8080`. |
| `Storage__SupabaseSecretKey` | Optional. A Supabase **secret** key (`sb_secret_…`, Project Settings → API Keys → Secret keys). Food photos and other artifact bytes then go to Supabase Storage instead of the database (migration 0035). Server-only: it bypasses row-level security, so never a `VITE_` value. Without it the API and `bsk` keep photos in the database only when it's on the same machine (localhost), and refuse them otherwise. |
| `Storage__SupabaseUrl` | Optional. Defaults to `VITE_SUPABASE_URL`. |
| `Storage__Bucket` | Optional. Defaults to `lifeos-artifacts`, created **private** on the first upload. |
| `Rewards__HomeTimeZone` | Optional. The IANA zone whose dates rewards and check-offs use (default `America/Los_Angeles`). If you change it, also run `ALTER DATABASE postgres SET bsk.home_zone = '<zone>'`, so the habit views agree (migration 0033): the API won't start while the two disagree. |

Same-origin API base is `/` (the client uses `window.location.origin`). Optional Docker build-arg `VITE_API_BASE_URL=/` is already the image default.

Templates: [`.env.example`](../../.env.example), `src/LifeOs.Api/appsettings.json`,
[`web/.env.example`](../../web/.env.example).

## Pipeline

| Workflow | Trigger | What it does |
|---|---|---|
| [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml) | pull request | `dotnet` tests (`test.ps1` equivalent), web lint/test/build, `docker build` with placeholder VITE_* (no push) |
| [`.github/workflows/deploy.yml`](../../.github/workflows/deploy.yml) | merge to `main`, tag `v*` | CI (which keeps the image it built, the `lifeos-image` artifact, for 7 days), then staging migrate+deploy, then production migrate+deploy (skipped unless repo variable `DEPLOY_PRODUCTION` is `true`) |
| [`.github/workflows/migrate.yml`](../../.github/workflows/migrate.yml) | reusable + manual dispatch | With `migrate`, `bsk migrate` against the chosen GitHub Environment; without it, `bsk migrate --pending` says in the run's summary what would be applied, and nothing is. Deploy and Migrate staging ask for it; a run by hand asks only when you pass `-f migrate=true`. With `deploy`, it first pushes the image to the app's Fly registry as it is (`skopeo copy --preserve-digests`, refused unless it comes to CI's digest), or run by hand checks the `image_digest` is in that registry, then after migrating `flyctl deploy --image registry.fly.io/<app>@<digest>`, then waits up to two minutes for `/health/ready` to answer ready. It builds nothing. The Fly config is the environment's, and a `v*` tag must be on `main` |

Staging uses GitHub Environment `staging` and [`fly.staging.toml`](../../fly.staging.toml)
(Fly app `lifeos-mz55-staging`; plain `lifeos-staging` is someone else's app).
Production uses GitHub Environment `production` (required reviewer) and
[`fly.toml`](../../fly.toml). Approving the production job runs migrate and
then deploy in that same job, so a new image cannot go live ahead of schema.

## Backups

Staging is backed up every night to OneDrive from Chris's PC: the database and photos,
restore-tested and encrypted. Setup, the restore drill and a real restore are in
[backup-restore.md](backup-restore.md). A migration that goes wrong can be undone by restoring
last night's copy.

## Rollback

Redeploy the previous Fly image by its digest; do **not** reverse migrations.

```powershell
fly releases --image --app lifeos-mz55-w
gh workflow run migrate.yml -f environment=production -f deploy=true -f image_digest=sha256:<previous>
# or, from your own machine (no readiness check):
fly deploy --app lifeos-mz55-w --image registry.fly.io/lifeos-mz55-w@sha256:<previous>
fly releases rollback --app lifeos-mz55-w
```

A rollback migrates nothing: the run's summary lists what `bsk migrate` would apply, and
the job checks the digest is in the app's registry before it deploys. For staging, the same with
`-f environment=staging` and the app `lifeos-mz55-staging`; the workflow picks the
environment's Fly config itself. Production must be approved within 7 days of the push: after
that the image artifact is gone and its job fails before it migrates. Re-run Deploy from the
start then; it builds the image again and staging runs it first.

Kernel migrations are **forward-only**. An image rollback leaves any already-applied
SQL in place. If a release mixed a breaking schema change with an old image that
cannot read it, apply a new forward migration and deploy a compatible image.
Never run `bsk migrate` down, and never let the API migrate its way out of the
problem.

## Health

- `GET /health` — liveness (process is up). Fly's HTTP check uses this.
- `GET /health/ready` — the writer and reader connections can `SELECT 1`
  (`"writer"` and `"reader"` in its answer). Returns 503 if either
  connection fails. Do not use this as the Fly machine check (a brief DB blip
  would take the machine out of rotation). Each release job checks it after its
  deploy and fails when it hasn't answered ready within two minutes, so a staging
  release that can't reach its database stops production's.

## First deploy: staging (Chris only)

Staging is the existing Supabase project (`lifeos`, us-west-2) served by the
Fly app `lifeos-mz55-staging`. Production stays off until
[Production later](#production-later). CI cannot sign in to Fly or Supabase for
you, so these steps are yours; the script does the wiring in between.

1. **Use the anon key in the SPA.** `VITE_SUPABASE_ANON_KEY` in
   `web/.env.local` must be the public **anon** key (Supabase → Project
   Settings → API Keys → `anon` `public`), never `service_role`. That value is
   served to every browser. `fly-setup.ps1` refuses a `service_role` or
   `sb_secret_` key.
2. **Install flyctl and sign in** (open a new terminal after installing so
   `fly` is on PATH):

   ```powershell
   pwsh -Command "iwr https://fly.io/install.ps1 -useb | iex"
   fly auth login
   ```

3. **Run the setup script** from the repo root:

   ```powershell
   ./scripts/fly-setup.ps1
   ```

   It reads the app name from `fly.staging.toml`, the connection strings from
   `.env`, the Supabase URL/anon key from `web/.env.local`, and
   `ALLOWED_EMAILS` from the API user-secrets, and the Storage secret key
   (`Storage__SupabaseSecretKey`, or `SUPABASE_SECRET_KEY`) from `.env` when
   it's there; without it, the app runs but refuses food photos. It checks that they all name the
   same Supabase project, shows what it will do, and asks before it:
   - creates the Fly app if it does not exist,
   - imports the seven runtime secrets, eight with the Storage key
     (`fly secrets import --stage`; values go over stdin, never a command line).
     The API's write connection is `BSK_WRITER_CONNECTION_STRING` when `.env`
     has it, else the owner's `BSK_CONNECTION_STRING`, and the other one is
     taken off the app,
   - sets `BSK_CONNECTION_STRING` and `FLY_API_TOKEN` (a deploy token scoped to
     this one app) on the `staging` GitHub Environment.

   Re-running is safe. If the app name is taken, change `app =` in
   `fly.staging.toml` and re-run.
4. **Allow the Fly origin to receive sign-ins.** Supabase → Authentication →
   URL Configuration:
   - **Site URL** = `https://lifeos-mz55-staging.fly.dev` (no trailing slash).
     Supabase accepts any return address on the Site URL's host.
   - **Redirect URLs** includes `http://localhost:5173`, so local Vite and the
     desktop strip's sign-in work.
   - Save each field.

   The SPA asks to return to `window.location.origin` (no trailing slash).
   Redirect URLs entries must match it exactly: `https://host/` or
   `https://host/**` does not match `https://host`. When nothing matches,
   Supabase silently sends the browser to the Site URL instead, which shows up
   as "localhost refused to connect". Google Cloud Console needs no change:
   Google returns to the Supabase callback, which is already registered.
5. **Deploy:** `gh workflow run deploy.yml` (or push to `main`). The run
   migrates staging, deploys, and skips production. Then open
   `https://lifeos-mz55-staging.fly.dev`:
   - `/health` and `/health/ready` are green
   - Google sign-in returns to the Fly origin and the allowlisted account can
     read and write
   - a request to `/api/*` with no bearer token is 401; a non-allowlisted
     Google account is 403
   - Fly logs show no `bsk migrate` on boot

## Switching the API to bsk_writer

The API wrote as the owner, which can drop the append-only triggers on `bsk.event`
and then rewrite the log. Migration `0071` adds `bsk_writer`, which owns nothing
(code review CR126). The API writes as it once `BSK_WRITER_CONNECTION_STRING` is set,
and as the owner until then, so no step below takes staging down. Staging switches
once, in this order (Chris only):

1. **Push** the commit with migration `0071`. Deploy migrates staging, which makes
   `bsk_writer` with no login, and deploys. The API still writes as the owner:
   nothing changes.
2. **Give the role a password.** Supabase (project `lifeos`) → SQL Editor:

   ```sql
   alter role bsk_writer with login password '<a-strong-random-password>';
   ```

   Save it in your password manager.
3. **Add it to `.env`**, beside the owner's string, which stays (`bsk`, the Pilot,
   the backup and CI's `bsk migrate` keep using it):

   ```
   BSK_WRITER_CONNECTION_STRING=Host=<the pooler host in BSK_CONNECTION_STRING>;Port=5432;Database=postgres;Username=bsk_writer.<project-ref>;Password=<that password>;SSL Mode=Require;Trust Server Certificate=true
   ```

4. **Stage it on Fly:** `./scripts/fly-setup.ps1`. It says "API writes as bsk_writer",
   stages `BSK_WRITER_CONNECTION_STRING` and takes `BSK_CONNECTION_STRING` off the Fly
   app (both staged, so the running machine doesn't change yet). GitHub keeps the
   owner's for `bsk migrate`.
5. **Deploy:** `gh workflow run deploy.yml`. It migrates nothing new, deploys the same
   image with the new secrets, and waits for `/health/ready`.
6. **Check:**
   - `https://lifeos-mz55-staging.fly.dev/health/ready` answers `"status":"ready"`.
   - Signed in, make an item, edit it, tick a habit and capture to the Inbox.
   - SQL Editor: `select usename, count(*) from pg_stat_activity where datname = current_database() group by usename;`
     lists `bsk_writer` (the API's writes) and `bsk_reader` (its reads).
   - `fly secrets list --app lifeos-mz55-staging` has `BSK_WRITER_CONNECTION_STRING`
     and no `BSK_CONNECTION_STRING`.

**If a write fails** with "permission denied" after the switch: take the
`BSK_WRITER_CONNECTION_STRING` line out of `.env`, run `./scripts/fly-setup.ps1`
(it puts the owner's string back on Fly and takes the writer's off) and
`gh workflow run deploy.yml`. Then tell an agent which write failed: the fix is a
new migration that grants it.

**Afterwards, one more push** (an agent's, once you say staging has switched): the
API stops falling back to the owner outside Development, and `fly-setup.ps1`
requires `BSK_WRITER_CONNECTION_STRING`, so the owner's password can't reach Fly
again by mistake. Until then the fallback is what keeps step 1 safe.

## Production later

Production is a **second** Supabase project. (When you get here, the
alternative is to promote the current project to production and create a fresh
staging project instead. Decide then.) Once per production setup:

1. [Supabase dashboard](https://supabase.com/dashboard) → **New project**,
   region `us-west-2` to sit near Fly `sjc`. Save the database password.
2. Put its session-pooler owner and reader strings, its URL and anon key, and
   `ALLOWED_EMAILS` in `.env.prod` (git-ignored). Apply schema with
   `./scripts/migrate-production.ps1`, then reset `bsk_reader` (migration `0005`
   ships the public local-dev password) and give `bsk_writer` its login
   (migration `0071` leaves it without one):

   ```sql
   alter role bsk_reader with password '<a-strong-random-password>';
   alter role bsk_writer with login password '<another-strong-random-password>';
   ```

   Add the `bsk_writer.<prod-ref>` string to `.env.prod` as
   `BSK_WRITER_CONNECTION_STRING`, so production's API never holds the owner's.

3. Supabase → Authentication → Providers → Google: enable it with the same
   Google OAuth client, and add the new project's callback
   `https://<prod-ref>.supabase.co/auth/v1/callback` to that client's
   authorized redirect URIs in Google Cloud Console. Turn off open sign-ups
   (the API allowlist is the real gate; this is defense in depth).
   Turn **off** the Email provider. An agent's token can set a password on the
   account, and with Email on that password would sign in as you (agent-access
   plan §4.4). The API refuses non-Google sessions anyway; this is the first wall.
   If agents will connect to production, also turn on Authentication → OAuth
   Server there, as in staging: authorization path `/oauth/consent`, dynamic
   registration on.
4. GitHub → Settings → Environments → `production`: add yourself as a
   **required reviewer**. Without it, a merge promotes schema and an image to
   production unattended.
5. Run the setup script for production:

   ```powershell
   ./scripts/fly-setup.ps1 -FlyConfig fly.toml -GitHubEnvironment production -EnvFile .env.prod
   ```

6. Supabase (prod) → URL Configuration: Site URL and Redirect URLs =
   `https://lifeos-mz55-w.fly.dev`.
7. Turn the production job on: `gh variable set DEPLOY_PRODUCTION --body true`.
   The next merge waits for your approval after staging, then migrates and
   deploys production in one job. Run the same checks as staging step 5.
8. Back it up: `./scripts/backup-setup.ps1 -Target production -EnvFile .env.prod -AgeRecipient age1…`
   (the same public key as staging). See [backup-restore.md](backup-restore.md).

Optional: `fly certs add your.domain` for a custom hostname.

## Local image check

Local check of the image against **staging** secrets (never prod) before the
first cutover:

```powershell
docker build -t lifeos:local .

docker run --rm -p 8080:8080 `
  -e BSK_WRITER_CONNECTION_STRING="<staging bsk_writer session-pooler>" `
  -e BSK_READER_CONNECTION_STRING="<staging reader session-pooler>" `
  -e Auth__Issuer=https://<staging-ref>.supabase.co/auth/v1 `
  -e Auth__Audience=authenticated `
  -e Auth__JwksUrl=https://<staging-ref>.supabase.co/auth/v1/.well-known/jwks.json `
  -e ALLOWED_EMAILS=you@gmail.com `
  -e VITE_SUPABASE_URL=https://<staging-ref>.supabase.co `
  -e VITE_SUPABASE_ANON_KEY=<staging-anon-key> `
  lifeos:local
```

Then `http://localhost:8080/health`, `/health/ready`, and the SPA at
`http://localhost:8080`. Sign-in still needs the staging origin on the
Supabase redirect allowlist (`http://localhost:8080`) for Google to return
here. Automated tests cover the allowlist independently: missing token → 401,
non-allowlisted verified email → 403, allowlisted verified email → 200. Do not
weaken JWT validation or `ALLOWED_EMAILS` to make a local OAuth redirect easier.

## Local API development (unchanged)

`dotnet run --project src/LifeOs.Api` with user-secrets and CORS for
`http://localhost:5173` (see `web/README.md`). Development may use local
Docker Postgres; it still refuses to start without JWT config and
`ALLOWED_EMAILS`.
