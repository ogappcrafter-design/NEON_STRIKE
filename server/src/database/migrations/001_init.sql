-- server/src/database/migrations/001_init.sql
-- NEON STRIKE — initial schema.
-- Accounts, ranked/MMR, per-hero mastery, match history, cosmetics inventory,
-- battle pass, honors, and the friends graph. Cosmetics-only economy (F2P).

CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- ── Accounts ────────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS players (
  id            UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
  username      VARCHAR(24) UNIQUE NOT NULL,
  email         VARCHAR(255) UNIQUE NOT NULL,
  password_hash VARCHAR(255) NOT NULL,
  display_name  VARCHAR(32),
  created_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
  last_login_at TIMESTAMPTZ,
  banned        BOOLEAN NOT NULL DEFAULT false
);

-- ── Ranked / lifetime stats ─────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS player_stats (
  player_id   UUID PRIMARY KEY REFERENCES players(id) ON DELETE CASCADE,
  mmr         INTEGER NOT NULL DEFAULT 1200,
  rank_tier   VARCHAR(24) NOT NULL DEFAULT 'Unranked',  -- Strip/Junction/Channel/Architecture/Stage IV/Cathedral
  rank_div    SMALLINT NOT NULL DEFAULT 0,              -- I/II/III -> 1/2/3
  wins        INTEGER NOT NULL DEFAULT 0,
  losses      INTEGER NOT NULL DEFAULT 0,
  games       INTEGER NOT NULL DEFAULT 0,
  win_streak  INTEGER NOT NULL DEFAULT 0,
  updated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- ── Per-hero mastery ────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS champion_mastery (
  player_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  hero        VARCHAR(32) NOT NULL,
  mastery_pts INTEGER NOT NULL DEFAULT 0,
  mastery_lvl SMALLINT NOT NULL DEFAULT 1,
  games       INTEGER NOT NULL DEFAULT 0,
  wins        INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (player_id, hero)
);

-- ── Match history ───────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS match_history (
  id            UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
  started_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
  ended_at      TIMESTAMPTZ,
  duration_sec  INTEGER,
  winning_team  SMALLINT,                               -- 0 Architecture, 1 Strip
  queue         VARCHAR(16) NOT NULL DEFAULT 'ranked'
);

CREATE TABLE IF NOT EXISTS match_participants (
  match_id    UUID NOT NULL REFERENCES match_history(id) ON DELETE CASCADE,
  player_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  team        SMALLINT NOT NULL,
  hero        VARCHAR(32) NOT NULL,
  role        VARCHAR(16),
  kills       INTEGER NOT NULL DEFAULT 0,
  deaths      INTEGER NOT NULL DEFAULT 0,
  assists     INTEGER NOT NULL DEFAULT 0,
  neon_earned INTEGER NOT NULL DEFAULT 0,
  corruption_peak SMALLINT NOT NULL DEFAULT 0,
  mmr_delta   INTEGER NOT NULL DEFAULT 0,
  won         BOOLEAN NOT NULL DEFAULT false,
  PRIMARY KEY (match_id, player_id)
);
CREATE INDEX IF NOT EXISTS idx_participants_player ON match_participants(player_id);

-- ── Cosmetics inventory (F2P: cosmetics only) ───────────────────────────────
CREATE TABLE IF NOT EXISTS inventory (
  player_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  item_type   VARCHAR(24) NOT NULL,                     -- skin / emote / ward / boost / banner
  item_id     VARCHAR(64) NOT NULL,
  acquired_at TIMESTAMPTZ NOT NULL DEFAULT now(),
  PRIMARY KEY (player_id, item_type, item_id)
);

-- ── Battle pass ─────────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS battle_pass (
  player_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  season      INTEGER NOT NULL,
  tier        INTEGER NOT NULL DEFAULT 0,
  xp          INTEGER NOT NULL DEFAULT 0,
  premium     BOOLEAN NOT NULL DEFAULT false,
  PRIMARY KEY (player_id, season)
);

-- ── Honors (post-match commendations) ───────────────────────────────────────
CREATE TABLE IF NOT EXISTS honors (
  id          UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
  match_id    UUID REFERENCES match_history(id) ON DELETE SET NULL,
  from_player UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  to_player   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  category    VARCHAR(24) NOT NULL,                     -- shotcaller / great-teammate / clutch
  created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_honors_to ON honors(to_player);

-- ── Friends graph ───────────────────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS friends (
  player_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  friend_id   UUID NOT NULL REFERENCES players(id) ON DELETE CASCADE,
  status      VARCHAR(12) NOT NULL DEFAULT 'pending',   -- pending / accepted / blocked
  created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
  PRIMARY KEY (player_id, friend_id),
  CHECK (player_id <> friend_id)
);
