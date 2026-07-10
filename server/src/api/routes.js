// server/src/api/routes.js
// REST API: accounts (register/login), profile, leaderboard, mastery, friends.
// Real-time matchmaking lives on the socket layer; this is the request/response
// surface for the client shell and web.
import { Router } from 'express';
import { z } from 'zod';
import { query, one } from '../database/db.js';
import { hashPassword, verifyPassword, signToken, requireAuth } from '../auth/auth.js';
import { mmrToRank } from '../matchmaking/RankCalculator.js';
import { config } from '../config.js';

export const router = Router();

// Express 4 does not forward rejected promises from async handlers to the error
// middleware — an unhandled rejection would hang the request. Wrap every async
// handler so DB/validation errors flow to the centralized error handler in index.js.
const wrap = (fn) => (req, res, next) => Promise.resolve(fn(req, res, next)).catch(next);

const credentials = z.object({
  username: z.string().min(3).max(24),
  email: z.string().email(),
  password: z.string().min(8).max(128),
});

// ── Auth ────────────────────────────────────────────────────────────────────
router.post('/auth/register', wrap(async (req, res) => {
  const parsed = credentials.safeParse(req.body);
  if (!parsed.success) return res.status(400).json({ error: 'invalid', details: parsed.error.flatten() });
  const { username, email, password } = parsed.data;

  const exists = await one('SELECT 1 FROM players WHERE username=$1 OR email=$2', [username, email]);
  if (exists) return res.status(409).json({ error: 'username or email taken' });

  const hash = await hashPassword(password);
  const player = await one(
    `INSERT INTO players (username, email, password_hash, display_name)
     VALUES ($1,$2,$3,$1) RETURNING id, username`,
    [username, email, hash]
  );
  await query('INSERT INTO player_stats (player_id, mmr) VALUES ($1,$2)', [player.id, config.mmrStart]);

  res.status(201).json({ token: signToken(player), player });
}));

router.post('/auth/login', wrap(async (req, res) => {
  const { username, password } = req.body || {};
  const player = await one('SELECT * FROM players WHERE username=$1', [username]);
  if (!player || !(await verifyPassword(password || '', player.password_hash)))
    return res.status(401).json({ error: 'bad credentials' });
  if (player.banned) return res.status(403).json({ error: 'account banned' });

  await query('UPDATE players SET last_login_at=now() WHERE id=$1', [player.id]);
  res.json({ token: signToken(player), player: { id: player.id, username: player.username } });
}));

// ── Profile ─────────────────────────────────────────────────────────────────
router.get('/me', requireAuth, wrap(async (req, res) => {
  const profile = await buildProfile(req.player.id);
  if (!profile) return res.status(404).json({ error: 'not found' });
  res.json(profile);
}));

router.get('/players/:id/profile', wrap(async (req, res) => {
  const profile = await buildProfile(req.params.id);
  if (!profile) return res.status(404).json({ error: 'not found' });
  res.json(profile);
}));

async function buildProfile(playerId) {
  const player = await one('SELECT id, username, display_name, created_at FROM players WHERE id=$1', [playerId]);
  if (!player) return null;
  const stats = await one('SELECT * FROM player_stats WHERE player_id=$1', [playerId]);
  const { rows: mastery } = await query(
    'SELECT hero, mastery_pts, mastery_lvl, games, wins FROM champion_mastery WHERE player_id=$1 ORDER BY mastery_pts DESC LIMIT 10',
    [playerId]
  );
  return {
    player,
    rank: stats ? mmrToRank(stats.mmr) : mmrToRank(config.mmrStart),
    stats: stats || null,
    topMastery: mastery,
  };
}

// ── Leaderboard ─────────────────────────────────────────────────────────────
router.get('/leaderboard', wrap(async (req, res) => {
  const limit = Math.min(100, parseInt(req.query.limit, 10) || 50);
  const { rows } = await query(
    `SELECT p.username, s.mmr, s.wins, s.losses
       FROM player_stats s JOIN players p ON p.id = s.player_id
      ORDER BY s.mmr DESC LIMIT $1`,
    [limit]
  );
  res.json(rows.map((r, i) => ({ rank: i + 1, ...r, ...mmrToRank(r.mmr) })));
}));

// ── Match history ───────────────────────────────────────────────────────────
router.get('/me/matches', requireAuth, wrap(async (req, res) => {
  const { rows } = await query(
    `SELECT m.id, m.ended_at, m.duration_sec, m.winning_team,
            mp.team, mp.hero, mp.kills, mp.deaths, mp.assists, mp.won, mp.mmr_delta
       FROM match_participants mp JOIN match_history m ON m.id = mp.match_id
      WHERE mp.player_id=$1 ORDER BY m.started_at DESC LIMIT 20`,
    [req.player.id]
  );
  res.json(rows);
}));

// ── Friends ─────────────────────────────────────────────────────────────────
router.get('/me/friends', requireAuth, wrap(async (req, res) => {
  const { rows } = await query(
    `SELECT p.id, p.username, f.status
       FROM friends f JOIN players p ON p.id = f.friend_id
      WHERE f.player_id=$1`,
    [req.player.id]
  );
  res.json(rows);
}));

router.post('/me/friends/:friendId', requireAuth, wrap(async (req, res) => {
  const { friendId } = req.params;
  if (friendId === req.player.id) return res.status(400).json({ error: 'cannot friend yourself' });
  await query(
    `INSERT INTO friends (player_id, friend_id, status) VALUES ($1,$2,'pending')
     ON CONFLICT (player_id, friend_id) DO NOTHING`,
    [req.player.id, friendId]
  );
  res.status(201).json({ ok: true });
}));
