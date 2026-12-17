# Project State

## Freshness rule
- Docs are current as of the last commit that touched this file (`git log -1 --format=%h -- docs/STATE.md`). Commits after it that did not update this file mean docs may be stale; run `/sync-docs`.

## Recent (max 10 lines; newest first; /wrap-up rolls older lines into "Older work")
- 2026-12-17: Appearance RESULT column + vs/at opponent prefixes: appearances items gained homeOrAway/result/scoreFor/scoreAgainst/penaltyFor/penaltyAgainst (MatchResultResolver reused, no extra queries); RESULT_TONES/RESULT_DOTS shared in src/lib/resultTones.ts; tests 282 -> 290.
- 2026-12-17: GET /api/players/{id}/stats (season/all-time, 400/404) with AppearanceMinutes, MatchResultResolver and shared PlayerMatchContribution; appearances gained minutesPlayed/minuteOutEstimated; match/event id fetches chunked at 50; tests 245 -> 282.
- 2026-12-17: player_appearances_v DDL captured into db/schema.sql with the unused-substitute filter (starter OR minute_in) — the CREATE OR REPLACE VIEW must still be applied on Supabase by hand.
- 2026-12-17: PlayerDetail stat cards (Apps/Starts/Minutes/Goals/Assists/Cards, W·D·L under Apps) + season dropdown ("All time" default, placeholderData); appearances table shows backend totals and "0' – FT" for estimated exits; npm build green.

## Older work
- Phases 1-3 closed: CI, db/schema.sql, test suite, two-club support (Chelsea 8455 / Strasbourg 9848), sync_runs + in-app sync bell, opponentCode, health checks, rate limit; AGENTS/.ignore/Copilot docs; FotmobBrowserClient (Playwright) replaced HttpClient after Fotmob 401; rate limit verified on Render.

## Next (ordered)
1. Move tracked-club abbr/leagueName into GET /api/teams and drop hardcoded TRACKED_TEAMS in FootballWeb/src/lib/teams.ts.
2. Reconciliation job for non-squad players; PHASE 3 should read the transfers table (and auto-create "back to parent club" rows for expired loan-ins).
3. Former players (open question: separate list vs filter on the players page).
4. Sync cadence (idea: skip unchanged players); only if timing becomes a problem.

## Open items
- README.md stale: sync schedule text and a FOTMOB_XMAS_TOKEN row; FootballWeb/README.md still has old Milestone 1 text.
- Rate limit follow-ups: RateLimiting section in appsettings.Development.json (PermitLimit ~600); frontend should not retry on 429 (FootballWeb/src/main.tsx retry: 1; FootballWeb/src/api/client.ts error message includes raw body).
- Deferred: Supabase.Postgrest >= 4.2.0 upgrade (changes DateTime handling app-wide); FootballWeb/src/components/common/States.tsx uses tokens missing from FootballWeb/tailwind.config.js; workflow fallback row for runs that die before the app starts; optional email notification; Manchester United shows code MU until its Fotmob id is added to FootballApi/Common/TeamCode.cs overrides.

## Data rules that are not obvious from the schema
- teams table holds only tracked clubs (8455, 9848).
- matches has one row per match_id; for Chelsea-Strasbourg matches the home side owns the row (MatchMapper.IsOwnedBy).
- Contract extensions are not transfers: excluded from buy/sell/loan stats, counted separately.
- Penalty shootouts: matches.penalty_home/penalty_away come from the FotMob PenaltyShootout event; score_home/score_away from fixtures include shootout goals.
- Loan stats are season-scoped by transfer_date; system-generated transfer rows (is_system_generated = true) are never deleted or merged by sync.
- Local FotmobSync runs write to the shared database (sync_runs rows with null trigger).
