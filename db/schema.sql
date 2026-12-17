-- FootballSystem database schema (PostgreSQL / Supabase, schema "public")
--
-- Snapshot taken from the Supabase schema dump on 2026-11-05, reordered so
-- tables are created after the tables they reference.
--
-- NOTES
--  * sync_runs and sync_run_phases come from the Supabase schema dump of 2026-12-16.
--  * The Supabase table dump lists constraints only, NOT standalone indexes.
--    Indexes below (section 5) come from pg_indexes on the live database,
--    also captured on 2026-11-05.
--  * All foreign keys use the default ON DELETE NO ACTION (none declare a rule).
--  * transfers_backup_20261102 is a one-off backup table and is intentionally
--    NOT part of this schema.

-- =========================================================
-- 1. Master data
-- =========================================================

CREATE TABLE IF NOT EXISTS public.competitions (
  competition_id bigint NOT NULL,
  name           text   NOT NULL,
  code           text   NOT NULL UNIQUE,
  last_updated   timestamptz DEFAULT now(),
  CONSTRAINT competitions_pkey PRIMARY KEY (competition_id)
);

CREATE TABLE IF NOT EXISTS public.positions (
  position_code text NOT NULL,
  position_name text NOT NULL,
  x_coord       double precision NOT NULL,
  y_coord       double precision NOT NULL,
  is_goalkeeper boolean DEFAULT false,
  CONSTRAINT positions_pkey PRIMARY KEY (position_code)
);

CREATE TABLE IF NOT EXISTS public.position_roles (
  id            bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  position_code text,
  role_name     text NOT NULL,
  role_short    text,
  is_premium    boolean DEFAULT false,
  is_default    boolean NOT NULL DEFAULT false,
  CONSTRAINT position_roles_pkey PRIMARY KEY (id),
  CONSTRAINT position_roles_position_code_fkey
    FOREIGN KEY (position_code) REFERENCES public.positions (position_code)
);

CREATE TABLE IF NOT EXISTS public.formations (
  id          bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  name        text NOT NULL UNIQUE,
  description text,
  is_popular  boolean DEFAULT true,
  CONSTRAINT formations_pkey PRIMARY KEY (id)
);

-- =========================================================
-- 2. Core entities
-- =========================================================

CREATE TABLE IF NOT EXISTS public.teams (
  team_id           bigint NOT NULL,
  name              text   NOT NULL,
  logo_url          text,
  coach_name        text,
  coach_nationality text,
  CONSTRAINT teams_pkey PRIMARY KEY (team_id)
);

CREATE TABLE IF NOT EXISTS public.players (
  player_id               bigint NOT NULL,
  team_id                 bigint,
  name                    text   NOT NULL,
  shirt_number            integer,
  date_of_birth           date,
  nationality             text,
  contract_until          date,
  market_value            numeric,
  status                  text DEFAULT 'Healthy',
  created_at              timestamptz DEFAULT now(),
  last_updated            timestamptz DEFAULT now(),
  preferred_position_code text,
  injury_description      text,
  transfer_status         text NOT NULL DEFAULT 'current',
  is_stub                 boolean NOT NULL DEFAULT false,
  current_team_id         bigint,   -- no FK declared
  CONSTRAINT players_pkey PRIMARY KEY (player_id),
  CONSTRAINT players_team_id_fkey
    FOREIGN KEY (team_id) REFERENCES public.teams (team_id),
  CONSTRAINT players_preferred_position_code_fkey
    FOREIGN KEY (preferred_position_code) REFERENCES public.positions (position_code)
);

-- No FKs on purpose in the current database: from/to clubs may be teams
-- that are not stored in public.teams.
CREATE TABLE IF NOT EXISTS public.transfers (
  id                       bigserial NOT NULL,
  player_id                bigint NOT NULL,
  player_name              text   NOT NULL,
  transfer_date            timestamptz NOT NULL,
  has_incomplete_timestamp boolean NOT NULL DEFAULT false,
  from_club_id             bigint NOT NULL,
  from_club_name           text   NOT NULL,
  to_club_id               bigint NOT NULL,
  to_club_name             text   NOT NULL,
  transfer_type            text   NOT NULL,
  on_loan                  boolean NOT NULL,
  fee_value                numeric,
  fee_text                 text,
  market_value             numeric,
  period_start             timestamptz,
  period_end               timestamptz,
  is_system_generated      boolean NOT NULL DEFAULT false,
  created_at               timestamptz NOT NULL DEFAULT now(),
  last_updated             timestamptz NOT NULL DEFAULT now(),
  contract_extension       boolean NOT NULL DEFAULT false,
  CONSTRAINT transfers_pkey PRIMARY KEY (id)
);

-- =========================================================
-- 3. Matches, lineups, events
-- =========================================================

CREATE TABLE IF NOT EXISTS public.matches (
  match_id         bigint NOT NULL,
  team_id          bigint,
  opponent_team_id bigint,   -- external/optional team reference, no FK
  opponent_name    text NOT NULL,
  competition_id   bigint,
  competition_name text,
  match_date       timestamptz NOT NULL,
  home_or_away     text CHECK (home_or_away = ANY (ARRAY['home', 'away'])),
  score_home       integer,
  score_away       integer,
  status           text NOT NULL DEFAULT 'UPCOMING',
  last_updated     timestamptz DEFAULT now(),
  penalty_home     integer,   -- shootout score; null = no shootout (score_home/away include it)
  penalty_away     integer,
  CONSTRAINT matches_pkey PRIMARY KEY (match_id),
  CONSTRAINT matches_team_id_fkey
    FOREIGN KEY (team_id) REFERENCES public.teams (team_id),
  CONSTRAINT matches_competition_id_fkey
    FOREIGN KEY (competition_id) REFERENCES public.competitions (competition_id),
  CONSTRAINT matches_penalty_check CHECK (
    (penalty_home IS NULL) = (penalty_away IS NULL)
    AND COALESCE(penalty_home, 0) >= 0
    AND COALESCE(penalty_away, 0) >= 0
  )

);

CREATE TABLE IF NOT EXISTS public.lineups (
  id           bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  type         text NOT NULL,
  created_at   timestamptz DEFAULT now(),
  updated_at   timestamptz DEFAULT now(),
  formation_id bigint,
  match_id     bigint,          -- one lineup per match (see uq_lineups_match)
  is_complete  boolean NOT NULL DEFAULT false,
  CONSTRAINT lineups_pkey PRIMARY KEY (id),
  CONSTRAINT lineups_formation_id_fkey
    FOREIGN KEY (formation_id) REFERENCES public.formations (id),
  CONSTRAINT lineups_match_id_fkey
    FOREIGN KEY (match_id) REFERENCES public.matches (match_id)
);

CREATE TABLE IF NOT EXISTS public.lineup_players (
  id            bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  player_id     bigint,
  position_code text,
  shirt_number  integer,
  is_starter    boolean DEFAULT true,
  minute_in     integer,
  minute_out    integer,
  custom_x      double precision,
  custom_y      double precision,
  lineup_id     bigint,
  role_id       bigint,
  CONSTRAINT lineup_players_pkey PRIMARY KEY (id),
  CONSTRAINT lineup_players_player_id_fkey
    FOREIGN KEY (player_id) REFERENCES public.players (player_id),
  CONSTRAINT lineup_players_position_code_fkey
    FOREIGN KEY (position_code) REFERENCES public.positions (position_code),
  CONSTRAINT lineup_players_lineup_id_fkey
    FOREIGN KEY (lineup_id) REFERENCES public.lineups (id),
  CONSTRAINT lineup_players_role_id_fkey
    FOREIGN KEY (role_id) REFERENCES public.position_roles (id)
);

CREATE TABLE IF NOT EXISTS public.match_events (
  id               bigserial NOT NULL,
  match_id         bigint NOT NULL,
  fotmob_event_id  bigint NOT NULL UNIQUE,   -- upsert conflict target
  event_type       text   NOT NULL,          -- goal | own_goal | yellow | yellow_red | red (enforced by mapper only)
  event_order      integer NOT NULL,         -- index in the source events array
  minute           integer NOT NULL,
  stoppage_time    integer,
  team_id          bigint,
  player_id        bigint,
  assist_player_id bigint,
  description_key  text,
  raw_payload      jsonb NOT NULL,
  created_at       timestamptz NOT NULL DEFAULT now(),
  last_updated     timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT match_events_pkey PRIMARY KEY (id),
  CONSTRAINT match_events_match_id_fkey
    FOREIGN KEY (match_id) REFERENCES public.matches (match_id),
  CONSTRAINT match_events_player_id_fkey
    FOREIGN KEY (player_id) REFERENCES public.players (player_id),
  CONSTRAINT match_events_assist_player_id_fkey
    FOREIGN KEY (assist_player_id) REFERENCES public.players (player_id),
  CONSTRAINT match_events_team_id_fkey
    FOREIGN KEY (team_id) REFERENCES public.teams (team_id)
);

-- =========================================================
-- 3b. Read model view
-- =========================================================
-- player_appearances_v: one row per lineup_players entry that counts as an
-- appearance, joined to its match. Captured verbatim from the live database
-- on 2026-12-17; the only intentional difference from that capture is the
-- last WHERE line (unused substitutes are not appearances):
--   AND (lp.is_starter OR lp.minute_in IS NOT NULL)
-- Run this CREATE OR REPLACE VIEW on Supabase when applying this schema.
-- Read model in code: FootballApi/Repositories/Lineup/PlayerAppearanceViewClean.cs.

CREATE OR REPLACE VIEW public.player_appearances_v AS
 SELECT lp.id AS lineup_player_id,
    lp.player_id,
    lp.lineup_id,
    l.match_id,
    m.match_date,
    m.opponent_name,
    m.competition_name,
    m.team_id AS played_for_team_id,
    lp.is_starter,
    lp.position_code,
    lp.role_id,
    lp.minute_in,
    lp.minute_out
   FROM lineup_players lp
     JOIN lineups l ON l.id = lp.lineup_id
     JOIN matches m ON m.match_id = l.match_id
  WHERE lp.player_id IS NOT NULL
    AND (lp.is_starter OR lp.minute_in IS NOT NULL);

-- =========================================================
-- 4. Sync bookkeeping
-- =========================================================

CREATE TABLE IF NOT EXISTS public.lineup_sync_attempts (
  match_id        bigint NOT NULL,
  attempts        integer NOT NULL DEFAULT 0,
  last_attempt_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT lineup_sync_attempts_pkey PRIMARY KEY (match_id)
);

CREATE TABLE IF NOT EXISTS public.sync_runs (
  id            bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  started_at    timestamptz NOT NULL DEFAULT now(),
  finished_at   timestamptz,                 -- NULL while the run is still going
  status        text NOT NULL DEFAULT 'running',  -- running | success | partial | failed
  trigger       text,                        -- GITHUB_EVENT_NAME (schedule | workflow_dispatch); NULL for local runs
  run_url       text,                        -- link to the GitHub Actions run
  pending_stubs integer,                     -- stub players still pending after PHASE 1b
  CONSTRAINT sync_runs_pkey PRIMARY KEY (id),
  CONSTRAINT sync_runs_status_check
    CHECK (status = ANY (ARRAY['running', 'success', 'partial', 'failed']))
);

CREATE TABLE IF NOT EXISTS public.sync_run_phases (
  id            bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
  run_id        bigint NOT NULL,
  phase_order   integer NOT NULL,
  name          text NOT NULL,
  status        text NOT NULL,               -- success | failed
  started_at    timestamptz NOT NULL,
  finished_at   timestamptz NOT NULL,
  error_message text,                        -- truncated to 500 chars; never returned by the API
  CONSTRAINT sync_run_phases_pkey PRIMARY KEY (id),
  CONSTRAINT sync_run_phases_status_check
    CHECK (status = ANY (ARRAY['success', 'failed'])),
  CONSTRAINT sync_run_phases_run_id_fkey
    FOREIGN KEY (run_id) REFERENCES public.sync_runs (id)
);

-- Indexes (from pg_indexes on the live database, captured 2026-12-16).
-- One row per (run, phase_order); also serves lookups of phases by run_id.
CREATE UNIQUE INDEX IF NOT EXISTS sync_run_phases_run_order_uq
  ON public.sync_run_phases (run_id, phase_order);

-- Serves "latest N runs" (GET /api/sync/runs).
CREATE INDEX IF NOT EXISTS sync_runs_started_at_idx
  ON public.sync_runs (started_at DESC);
-- Row Level Security is enabled on both tables. The anon role only has
-- read-only (SELECT) policies; writes come from FotmobSync. Policy
-- definitions are not captured by the table dump.
ALTER TABLE public.sync_runs       ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.sync_run_phases ENABLE ROW LEVEL SECURITY;

-- =========================================================
-- 5. Constraints expected by sync code -- VERIFY before enabling
-- =========================================================
-- The sync services upsert with these conflict targets. PostgREST/Supabase
-- needs a matching UNIQUE constraint or unique index for each, otherwise the
-- upsert fails. The dump above does not show them. Check pg_indexes on the
-- live database first; only uncomment what is genuinely missing, and check
-- for duplicate rows before creating a unique index.
--
-- CREATE UNIQUE INDEX IF NOT EXISTS lineup_players_lineup_player_uidx
--   ON public.lineup_players (lineup_id, player_id);
--
-- CREATE UNIQUE INDEX IF NOT EXISTS transfers_player_date_to_club_uidx
--   ON public.transfers (player_id, transfer_date, to_club_id);