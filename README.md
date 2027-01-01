# LifeOS — Life Kernel

Chris's personal life tracker, in daily use on staging with his real data. It
began as Stage 1 of the Life Kernel, a test of whether the
[Life ontology](docs/ontology.md) survives contact with real daily use
([epic #1](https://github.com/csdelan/LifeOS/issues/1)): a PostgreSQL schema, the
`bsk` command-line interface and a set of diagnostic queries. It survived, and
these were built on the same core since:

- an ASP.NET Core API and a React web app (Tasks, Habits, the Calendar, the Food
  Log, Activity from the Oura Ring, Home, Measurements, Reviews, Rewards and XP);
- `/mcp`, the connector Chris's agents read through, and capture to when he
  allows it ([docs/pilot/agent-access-plan.md](docs/pilot/agent-access-plan.md));
- the WinForms Pilot, the first app, which Chris still runs.

What each feature does and why is in its plan under [docs/pilot](docs/pilot);
[docs/README.md](docs/README.md) lists them. Notes for agents working on the code
are in [AGENTS.md](AGENTS.md).

## High-level goals

> **A note on the name.** "BlueSkies" is also the name of an existing personal
> **trading system**, and that is no coincidence: BlueSkies Life Intelligence
> (this project, with the Life Kernel as Stage 1) **builds upon** the trading
> system's architecture. The trading system executes and manages market
> activity; the same event-sourced, continuously-learning foundations are
> carried forward and generalized here to manage a life rather than a portfolio.
> New readers should treat this as an evolution of that architecture, not an
> unrelated project that happens to share a name.

**The BlueSkies Life Intelligence vision.** BlueSkies is a continuously
learning personal intelligence system that helps me live and work in alignment
with my chosen identity, values, goals, projects, and commitments.

- **Builds a trustworthy, evolving model of my life.** It develops its
  understanding from configurable data sources, direct interaction, observed
  events, reflection, and the outcomes of earlier decisions.

- **Protects my attention.** It surfaces what matters now, filters out
  irrelevant noise, flags neglected commitments and conflicts, and presents only
  the most useful next actions for my current focus.

- **Acts as an adaptive coach and thinking partner.** It helps me establish the
  rules, habits, and strategies that move me toward who I want to become. It may
  intervene when I drift, but its interventions stay explainable, configurable,
  respectful of my autonomy, and bounded by explicit limits. It learns the
  timing, communication style, and coaching techniques that help me most —
  without deception, coercion, or unhealthy optimization.

- **Is my launchpad for delegating work** to people and AI agents. It picks the
  right resources, supplies context, controls permissions, tracks progress,
  triages their questions, and escalates only the decisions that genuinely need
  me.

- **Works across every interface** — mobile, desktop, voice, text, wearables,
  and whatever comes next. These are different doors into the same authoritative
  personal intelligence, not separate systems.

- **Accumulates a governed history** of my events, goals, decisions,
  commitments, habits, projects, observations, and outcomes. As AI and
  human-computer interfaces advance, this history enables increasingly ambient
  and proactive assistance.

The long-term destination is a trusted cognitive companion that understands how
I think and what I care about deeply enough to guide me with minimal effort —
even through future interfaces such as BCI — while leaving me in control of my
identity, choices, attention, and life.

## Requirements

- [.NET SDK 10.0](https://dotnet.microsoft.com/) (pinned in `global.json`)
- [Docker](https://www.docker.com/) — for local Postgres and for the
  Testcontainers-based integration tests
- PowerShell 7+ (for `run.ps1` / `test.ps1`)

## Layout

```
db/
  migrations/             Versioned SQL migrations, named NNNN__name.sql
  schema/current.sql      Every table, view and function as the migrations leave them
  diagnostics/            The `bsk check` rules, one SQL file each
src/
  LifeOs.Domain           Domain model (entities, rules)
  LifeOs.Application      Transport-neutral application services: every write goes through them
  LifeOs.Infrastructure   Npgsql + Dapper data access and the migration runner
  LifeOs.Cli              The `bsk` executable (System.CommandLine)
  LifeOs.Api              ASP.NET Core door into Application: /api, /mcp, and the SPA in prod
  LifeOs.Desktop          The desktop strip (WPF): today's Tasks, the timer and the Spark box
  LifeOs.Pilot            The WinForms app; writes by running an installed `bsk`
web/                      React + Vite SPA (mock mode with no API configured)
tests/
  LifeOs.Tests            xUnit v3 + Testcontainers integration tests
  rules/                  Shared cases for kernel rules the web copies
docs/                     The ontology, feature plans and agent notes (docs/README.md)
scripts/                  Deploy, migrate, backup, seed and code-generation scripts
Dockerfile                Multi-stage image: SPA + API
fly.toml / fly.staging.toml
run.ps1                   Build the solution (and optionally run `bsk`)
test.ps1                  Run the test suite
docker-compose.yml        Local persistent Postgres for interactive use
```

The layers depend inward only: `Cli` and `Api` → `Infrastructure` → `Application` →
`Domain`. Both doors compose the same Application services, so a rule holds whichever
door a write comes through.

## Build and test

From a clean clone:

```powershell
./run.ps1        # restore + build the whole solution
./test.ps1       # run the test suite (needs Docker running)
```

`run.ps1` also forwards arguments to the CLI, e.g. `./run.ps1 migrate --json`.
`test.ps1` forwards arguments to the test runner, e.g.
`./test.ps1 --filter-class LifeOs.Tests.SmokeTests`.

Tests are xUnit v3 on Microsoft.Testing.Platform. `test.ps1` runs the test
project directly (xUnit's recommended way to launch an MTP test app) rather than
via `dotnet test`.

## Local database

The test suite manages its own throwaway Postgres via Testcontainers and needs
no setup beyond a running Docker daemon. For interactive local use, start the
persistent development database and apply migrations:

```powershell
docker compose up -d
./run.ps1 migrate
```

This uses the local development connection string
`Host=localhost;Port=5432;Database=lifeos;Username=lifeos;Password=lifeos`.
Override it with `--connection` or the `BSK_CONNECTION_STRING` environment
variable.

## Hosting on Supabase (staging)

Local Docker is the **dev** database. A Supabase cloud project is the
**staging** database, reachable from any computer. `bsk migrate` stays the
single source of truth for schema everywhere — Supabase is just the Postgres
host you point it at, so promoting is "run the same migrations against the
staging connection string." GitHub Actions
([`migrate-staging.yml`](.github/workflows/migrate-staging.yml) for a manual
staging apply; [`deploy.yml`](.github/workflows/deploy.yml) on merge to `main`)
runs `bsk migrate` then deploys. Production is a second Supabase project gated
by a required reviewer — see [`docs/pilot/deploy.md`](docs/pilot/deploy.md).
`scripts/migrate-staging.ps1` / `scripts/migrate-production.ps1` do the same
schema apply by hand. `scripts/fly-setup.ps1` creates a Fly app, loads its
runtime secrets, and gives GitHub Actions the deploy token for it.

Full database setup: [`docs/pilot/supabase-hosting.md`](docs/pilot/supabase-hosting.md).
Production cutover (Fly, secrets, OAuth): [`docs/pilot/deploy.md`](docs/pilot/deploy.md).

**Backups.** A scheduled task on Chris's PC backs staging up every night to OneDrive
(`scripts/backup.ps1`). Each copy is the database and new photos, restore-tested in a scratch
Postgres and encrypted with age to a key only Chris holds, with the notes vault's Git history
as a bundle checked by a clone. It reads as `bsk_backup`, a role
that reads everything and writes nothing (migration 0046). Setup, the quarterly restore
drill and a real restore are in [`docs/pilot/backup-restore.md`](docs/pilot/backup-restore.md).

## Migrations

Migrations are plain SQL under `db/migrations`, named `NNNN__name.sql` (e.g.
`0001__baseline.sql`) and applied in ascending version order. They are embedded
into `LifeOs.Infrastructure` so the runner works from any working directory.

The runner (`bsk migrate`, and `MigrationRunner` in code):

- creates a `public.schema_migrations` history table if needed, with row level
  security on so only its owner can see it (Supabase's REST API would otherwise
  expose it to the public anon key),
- applies each not-yet-recorded migration inside its own transaction,
- is safe to re-run — already-applied migrations are skipped, and one whose SQL
  has changed since it was applied is rejected rather than silently re-run.

Migrations are immutable once applied. To change the schema, add a new migration
with the next version number.

## Source and derived layers

Source-of-truth tables live in the `bsk` schema; derived, rebuildable
projections live in `bsk_derived`. Nothing in `bsk_derived` is canonical — it is
regenerated from `bsk` on demand. See [the ontology design document](docs/ontology.md)
for the three-layer model, the full vocabulary, and how each layer maps to the
high-level goals above.

`subject_current` (the first projection, from Stage 1) folds `state_change` events to
the current status of each subject. A status changes only by appending a
`state_change` event whose payload names the subject and new status:

```json
{ "subject_id": "<uuid>", "status": "<text>" }
```

`bsk rebuild` truncates and repopulates every derived table from source inside a
transaction. Its output is deterministic and byte-comparable across runs. Use
`bsk rebuild --verify` to diff the materialized state against source and report
any drift without changing anything:

```powershell
./run.ps1 rebuild            # regenerate derived tables
./run.ps1 rebuild --verify   # report drift (exit 1 if drifted), change nothing
```

## Diagnostics (`bsk check`)

`bsk check` runs the deterministic SQL diagnostics and prints an evidence-bearing
report — every finding names the subject it concerns, the rule that fired, and
the evidence rows (event/relation ids) that triggered it. Explaining itself is
built in: no finding is unexplained.

```powershell
./run.ps1 check                 # run every diagnostic, grouped by kind
./run.ps1 check --only neglect  # run one
./run.ps1 check --json          # machine-readable, for downstream consumers
```

Findings are advisory, not a pass/fail gate: a completed run exits 0 whether or
not it flagged anything, so `bsk check` composes in scripts. `--json` carries the
findings (and their evidence arrays) as data.

Each diagnostic is a plain SQL file under `db/diagnostics`, embedded into
`LifeOs.Infrastructure` and run inside a single read-only transaction — the
runner never involves a model. There are seven today (neglect, breach, wishes,
drift, unclosed loops, decorative identity and constraint). See
[`db/diagnostics/README.md`](db/diagnostics/README.md) for the file-naming and
result contract every diagnostic must satisfy.

## Read-only access (`bsk_reader`)

Every write goes through the Application services, from `bsk`, the API or `/mcp`.
Outside programs read Postgres directly through the `bsk_reader` role, which has
`USAGE` + `SELECT` and no write grants.
Flattened views unpack common jsonb attributes into columns for convenience:
`bsk.v_subject`, `bsk.v_event`, `bsk.v_subject_relation`, `bsk.v_subject_event`,
and `bsk.v_subject_current`.

Point read-only consumers (Python, BI, ad-hoc `psql`) at `bsk_reader`; never at
the owner used by `bsk migrate` / `bsk rebuild`. The API writes as `bsk_writer`
(migration 0071), which reads and writes every table but owns none. The role's password in
migration 0005 is a **local-development** credential (matches
`docker-compose.yml`); production supplies its own.

A Python script proves the door end-to-end (reads succeed, writes are rejected):

```bash
pip install "psycopg[binary]"
python scripts/verify_reader.py     # uses BSK_READER_DSN, or the local dev default
```
