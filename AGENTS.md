# Repo map

## Projects
- FootballApi: ASP.NET Core read API.
- FotmobSync: Quartz.NET + Playwright ETL worker; supports `--run-once`.
- FootballSystem.Shared: clean models + `SupabaseClientFactory`.
- FotmobSync.Tests: .NET unit tests.
- FootballWeb: React/Vite/Tailwind frontend.
- docs/: business logic, database schema, and JSON samples.
- db/schema.sql: source of truth for tables, columns, constraints and indexes.
- .github/workflows/: ci.yml (restore, Release build, Release test on master pushes and PRs) and fotmob-sync.yml (weekly cron + manual run of FotmobSync).
- docs/STATE.md: current status, next steps, open items; read it first every session.
- Follow the data flow: FotMob -> FotmobSync -> Supabase (PostgreSQL) -> FootballApi -> FootballWeb.

## Commands

| Action | Working directory | Command | Verification |
|---|---|---|---|
| Build solution | Repository root | `dotnet build FootballSystem.slnx` | Verified: succeeded |
| Test solution | Repository root | `dotnet test FootballSystem.slnx` | Verified: 245 passed |
| Run API | Repository root | `dotnet run --project FootballApi` | (unverified: not run per instruction) |
| Run worker | Repository root | `dotnet run --project FotmobSync` | (unverified: not run per instruction) |
| Run worker once | Repository root | `dotnet run --project FotmobSync -- --run-once` | (unverified: not run per instruction) |
| Web development server | FootballWeb | `npm run dev` | (unverified: not run; would start a server) |
| Build web app | FootballWeb | `npm run build` | Verified: succeeded |

## Secrets
- Never print or commit service-role keys.
- Read configuration from appsettings, user secrets, or environment variables.

## Command use
- Run web commands from `FootballWeb`.
- Do not run the API or worker unless the task requires it.
- Do not run FotmobSync locally unless the user asks; it writes to the shared live Supabase database.
- Prefer these verified commands over guessed project-specific variants.

## Conventions

### ETL and API
- Keep FotmobSync independent of FootballApi repositories; use `SupabaseClientFactory` directly in the ETL layer.

- Keep `*Upsert` write projections separate from `*Clean` full read models; do not merge them.

- Keep foreign-key joins in the Repository layer; do not make services follow foreign keys themselves.

- Defend against duplicate-key crashes with the `GroupBy().First()` pattern.

- Apply ordering before calling `.Range()` for pagination.

- Do not reuse a postgrest-csharp query builder after `.Count()`; `.Get()` can silently return empty.

- Avoid `Filter<bool>` in postgrest-csharp; use the `"true"` or `"false"` string literal.

- Follow neighboring patterns for static mapper classes, middleware-handled exceptions, and service null-versus-throw behavior.

### Frontend
- Keep `api/*.ts` as a pure fetch layer.

- Put hooks in existing `features/*/hooks.ts` modules; adopt `hooks/use*.ts` only if that shared location is introduced.

- Mirror backend DTOs with camelCase frontend types.

- Mark client-side workarounds with `TODO(backend)`.

### Tests
- Keep tests pure unit tests; do not use a database, network, or Playwright.

- Name tests `Method_Scenario_ExpectedResult`.

- Follow existing test framework, assertion, and feature-folder patterns.

- Never change production code just to make a test pass.

## Docs routing

| Task | Read only |
|---|---|
| Sync, mappers, or ETL | `docs/business_logic.md` ETL sections + `docs/json_samples.md` |
| Tables, columns, models, constraints | `db/schema.sql` (DDL) + `docs/database_schema.md` (meaning and code usage) |
| Status, what is next, known issues | `docs/STATE.md` |
| API routes | `docs/business_logic.md` section `Data Delivery Interface` |
| UI-only task | None of the backend docs |

- Find headings with grep first, then read only the needed section with an offset and limit.

- Do not read whole docs; keep each documentation read targeted.

- Treat docs as code-level facts; treat database constraints as unverified unless explicitly confirmed.

- Do not assume deployed database behavior from source-level documentation.

## Definition of Done

- Keep the solution build green.

- Run .NET tests when .NET code changes and keep them green.

- Run `npm run build` when FootballWeb changes and keep it green.

- Update the matching doc section in the same task when a route, DTO, model, mapper, or sync behavior changes.
- Update `docs/STATE.md` (Recent list) when the task changes project status; run `/wrap-up` at the end of a session.

## Working rules

- Present a plan and wait for approval before editing for cross-cutting changes.

- Keep each tool call small and focused.

- Do not commit `FootballWeb/tsconfig.tsbuildinfo`.

- Do not edit files outside the task scope.

- Report anything unverified instead of guessing.

- Preserve unrelated worktree changes; do not revert changes you did not make.
- At session start run `/start`; the docs may be behind the code if commits exist after the last commit that touched `docs/STATE.md`.
