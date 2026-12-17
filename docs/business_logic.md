# FootballSystem — Core Entities & Business Workflows

## 1. Core Entities

The system's data architecture is organized into three primary groups within the PostgreSQL database.

---

## Master Data Group

### Competitions

Stores information about football tournaments, such as:

- V-League
- Premier League

### Formations

Defines tactical schemes, including:

- 4-3-3
- 3-5-2

### Positions

Categorizes pitch positions, including:

- Position coordinates (`x`, `y`)
- Visual formation rendering support

### PositionRoles

Defines specific tactical roles for players, such as:

- Trequartista
- Box-to-Box Midfielder

---

## Core Entities Group

### Teams

Maintains club records, including:

- Team names
- Logos
- Coaching staff information

### Players

Stores comprehensive player profiles with key data points for AI analysis, including:

- Player status
- Market value
- Tactical profile
- Position metadata

Player status includes `status`, `injury_description`, and `transfer_status`. The `transfers` table stores the transfer history used to resolve tracked-team player status.

---

## Match & Lineup Group

### Matches

Records:

- Match schedules
- Historical results
- Opponent details

### Lineups

Manages match-day squad selections linked to tactical formations.

### LineupPlayers

The most granular entity in the system.

Tracks:

- Which player occupied a specific position/role
- Exact playing time
- Tactical assignment during the match

### MatchEvents

Stores mapped FotMob goals and cards, preserving each source event as `raw_payload`. Other event types are currently skipped by the mapper.

---

# 2. Key Business Workflows

The project focuses on automating the football data lifecycle through several critical workflows.

---

## End-to-End ETL (Extract - Transform - Load)

### Extract

Fetches all FotMob data through `FotmobBrowserClient`: team and match-detail JSON from `/api/data/teams` and `/api/data/matchDetails`, and player data from the player API response, which falls back to the player page's `__NEXT_DATA__`.

### Transform

Uses specialized **Mappers** to map raw models into Supabase clean/upsert models. This repository does not include SQL migrations or DDL to verify every deployed constraint.

### Load

Executes **Upsert operations** to reliably populate the Supabase database.

---

## Player Detail Browser Extraction

### Playwright-Based Scraping

Uses a headless Playwright (Chromium) browser. Team, match and player data all go through `FotmobBrowserClient`: it loads the corresponding FotMob page, FotMob's JavaScript signs the API requests, and the client captures the matching response. No static FotMob x-mas token is required.

### Team, Match and Player Data

- Team data: loads `/teams/{teamId}/overview` and captures `/api/data/teams` (query `id`).
- Match detail: loads `/match/{matchId}` and captures `/api/data/matchDetails` (query `matchId`).
- Player data: loads `/players/{playerId}` and prefers the `/api/data/playerData` response (query `id`).

### Stable Data Extraction

When the player API response is unavailable or its ID does not match, the client falls back to the page's `__NEXT_DATA__`: it reads `props.pageProps.data` when its player ID matches, with `props.pageProps.fallback["player:{playerId}"]` as a second fallback. The code does not guarantee a CAPTCHA/Turnstile bypass.

---

## Automated Synchronization (Scheduled Refresh)

### Quartz.NET Background Jobs

Uses Quartz.NET `DailyFotmobSyncJob`. The cron defaults to `0 0/30 * * * ?` (every 30 minutes); `RunOnStartup` defaults to true, and checked-in appsettings sets the scheduler delay to 0 seconds. `--run-once` skips Quartz and invokes the sync runner once. The separate `Worker` background service only logs periodically and is not registered by `Program.cs`.

### Dependency Synchronization

Player detail sync upserts the player's primary position and a position role. Lineup sync maps `positionId` to a position code and resolves a default role where `is_default` is true.

### Club Refresh Workflow

`ClubRefreshWorkflow` loads a team snapshot and runs team sync, match sync, squad sync, transfer sync, then transfer-status resolution/sync. `FotmobSyncRunner` currently syncs team IDs `8455` (Chelsea FC) and `9848` (RC Strasbourg Alsace).

Match sync upserts fixtures, then backfills finished matches for that team that do not yet have a lineup. `MatchLineupWorkflow` loads match details, syncs the lineup, tracked-team starters/substitutes, and supported events. Match event mapping currently handles goals and cards only.

Squad sync excludes the coach group, fetches each player's detail through the browser client, and waits six seconds between player requests. Player profile sync preserves an existing transfer status; the following workflow resolves status from the latest transfer record, including expired loans.

### Sync Run Bookkeeping

`SyncRunRecorder` writes one `sync_runs` row when a run starts (status `running`, `trigger` from `GITHUB_EVENT_NAME`, null for local/Quartz runs, `run_url` from the GitHub environment) and writes the final status and `finished_at` at the end. Final stored statuses:

- `success` — the workflow completed and every phase succeeded.
- `partial` — the workflow completed but at least one phase failed.
- `failed` — the workflow did not complete (aborted, cancelled, or an exception escaped).

`interrupted` is never stored: the API reports a `running` run older than 35 minutes as `interrupted`. One `sync_run_phases` row is written per phase (8 phases, including "Load team snapshots"), with `error_message` truncated to 500 characters. `pending_stubs` is recorded after PHASE 1b. Bookkeeping failures are only logged and never break the sync.

### GitHub Actions Schedule

`.github/workflows/fotmob-sync.yml` ("Fotmob Weekly Sync") runs `FotmobSync` with `--run-once` on the weekly cron `0 2 * * 2` (Tuesday 02:00 UTC), plus a manual `workflow_dispatch` trigger. The job runs on `ubuntu-24.04` with a 30 minute timeout and supplies the Supabase secrets.

---

## Automated Data Integrity Maintenance

### Timestamp Behavior

Timestamp assignments are performed by the player and lineup sync paths.

No SQL trigger/function definitions are present in this repository; database-side timestamp behavior must be verified against the deployed schema.

### Delete Behavior

No delete-rule definitions are present in the source files documented here.

Confirm any cascade, set-null, or restrict behavior in the deployed database.

---

## Data Delivery Interface

### FootballApi

The `FootballApi` project is an ASP.NET Core controller-based API that:

- Provides consistent and cleaned data to the frontend
- Shares the same database with the worker service
- Serves as the centralized data access layer

Implemented read routes include:

- `GET /api/sync/runs` (filter: `limit`, default 5, max 20): recent GitHub Actions sync runs with status (`running | success | partial | failed | interrupted`), duration, trigger, run URL, pending stub count, and the names of failed phases. A `running` run older than 35 minutes is reported as `interrupted`. Local and Quartz runs (no trigger) are excluded. Phase `error_message` is never returned, and timestamps are normalized to UTC.
- `GET /api/matches` (filters: `fromDate`, `toDate`, `season`, `opponent`, `status`, `page`, `pageSize`) and `GET /api/matches/{matchId}`
- `GET /api/matches/{matchId}/lineup`
- `GET /api/players` (filters: `search`, `teamId`, `positionCode`, `nationality`, `transferStatus`, `page`, `pageSize`), `GET /api/players/{playerId}`, and `GET /api/players/{playerId}/appearances`
- `GET /api/players/{playerId}/stats` (filter: `season`; omitted, empty, or `all` = all time; unknown code = 400): aggregate stats for one player — `Apps`, `Starts`, `Minutes`, `Wins`/`Draws`/`Losses`, `Goals`, `Assists`, `YellowCards`, `RedCards`. See "Player stats and minutes rules" below.
- `GET /api/competitions` and `GET /api/seasons`
- `GET /api/transfers` (supports player, club, transfer-type, loan, contract-extension, date/season, and pagination filters)
- `GET /api/transfers/statistics` (filters: `season`, `teamId`, `onLoan`)

Season definitions come from the validated `Seasons` options. Match and transfer season filters constrain any supplied date range to the configured season boundaries.

### Player stats and minutes rules

`GET /api/players/{playerId}/stats` aggregates server-side from the `player_appearances_v` view plus `matches` and `match_events` (no per-match N+1 queries; match/event id fetches are chunked at 50 ids). Definitions:

- **Appearance**: a `lineup_players` row that is a starter (`is_starter = true`) or has a recorded entry minute (`minute_in IS NOT NULL`). Unused substitutes are excluded — the view's WHERE enforces this (`AND (lp.is_starter OR lp.minute_in IS NOT NULL)`), so the code never re-filters.
- **Minutes** (`AppearanceMinutes.Compute`): `start = minuteIn ?? 0`; `end = minuteOut ?? (matchHadShootout ? 120 : 90)`; `minutesPlayed = max(0, end - start)`; `minuteOutEstimated = minuteOut is null`. A missing exit minute means "played until full time" — it is never coerced on the wire for the appearances list, but the stats sum does use the estimate. Limits: stoppage time is ignored, and extra time decided without a shootout is undercounted because the shootout flag is the only signal available.
- **Goals/assists**: one shared helper (`PlayerMatchContribution`) serves both the appearances list and the stats endpoint. Goals are `event_type = "goal"` with `player_id` (own goals excluded); assists are `assist_player_id` regardless of event type.
- **Cards**: `YellowCards` counts `event_type = "yellow"`; `RedCards` counts `red` and `yellow_red` (second-yellow dismissal counts as a red).
- **W/D/L** (`MatchResultResolver`, pure static, owner perspective): for every view row `played_for_team_id` equals the match owner `matches.team_id`. Shootout goals are subtracted first (`MatchScoreExtensions.RegularScore*`); a level regular score is decided by the shootout when both penalty values are known and unequal, otherwise it is a draw. Matches that are not `FINISHED` or have null scores return null and are not counted, so `Wins + Draws + Losses` may be less than `Apps`. This is the C# twin of `matchOutcome` in `FootballWeb/src/lib/format.ts`; the two must stay in sync.
- **Appearance list result fields**: each `GET /api/players/{playerId}/appearances` item also carries `homeOrAway` (as stored on `matches`), `result` (`"W" | "D" | "L" | null` via `MatchResultResolver`), `scoreFor`/`scoreAgainst` (regular-time, played-for-team perspective, null whenever `result` is null) and `penaltyFor`/`penaltyAgainst` (shootout, both null without a shootout). Computed in `PlayerAppearanceMapper.ToRecords` from the matches already batched for the page — no extra queries.

### Health Endpoints

- `GET /health`: liveness only. Reports the process as up without touching Supabase; Render uses it, and it is exempt from rate limiting.
- `GET /health/ready`: readiness. Runs a Supabase connectivity check with a 5 second timeout and returns `503` when the database is unreachable.

### Rate Limiting

The API applies a global fixed-window rate limit per client IP: 60 requests per 60 seconds by default, configurable through the `RateLimiting` settings (`PermitLimit`, `WindowSeconds`). A blocked request returns `429` with a `Retry-After` header and an `application/problem+json` body. `/health` is exempt. The client IP is the request's remote address, which behind Render is populated from `X-Forwarded-For` by the forwarded-headers middleware.

### Team Codes

Match summaries and match detail expose `OpponentCode`, and the player profile exposes `CurrentTeamCode`. All are computed at read time by `TeamCode.For`. For internal matches between the tracked clubs (Chelsea/Strasbourg), the match list first flips the row to the viewpoint of the requested team, then computes the code, so it always describes the opponent of the team being viewed. Resolution order:

1. An override table keyed by team id (`8455` → `CFC`, `9848` → `RCSA`, `8456` → `MCI`, `10203` → `NFO`).
2. The initials of a multi-word name, up to 3 letters.
3. The first 3 letters of a single-word name.
4. `---` for an empty or `Unknown` name.

---

# System Architecture Summary

The FootballSystem project is designed around:

- Automated football data collection
- Data normalization
- Tactical modeling
- Referential integrity
- Scheduled synchronization
- Stable API delivery

The architecture combines:

- PostgreSQL
- Supabase
- Quartz.NET
- Playwright
- ASP.NET Core controllers

to synchronize FotMob data and serve it through FootballApi. AI analysis and database-side constraints are not implemented or verifiable from the source files documented here.

## Open Questions

- `QuartzSyncOptions.CronSchedule` defaults to every 30 minutes, while its XML summary comment says every 15 minutes; verify the intended schedule.
