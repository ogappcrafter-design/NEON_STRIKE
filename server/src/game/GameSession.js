// server/src/game/GameSession.js
// Backend view of a single match. The Unity dedicated server runs the
// authoritative simulation; this object tracks lobby/champion-select state and,
// when the game server reports the final result, reconciles it to the database
// (match history, MMR, stats, mastery).
import { query, tx } from '../database/db.js';
import { computeDelta, masteryLevel } from '../matchmaking/RankCalculator.js';

export class GameSession {
  constructor(descriptor) {
    this.id = descriptor.id;
    this.descriptor = descriptor;
    this.phase = descriptor.phase || 'champion_select';
    this.picks = {};        // playerId -> hero
    this.ready = new Set();
    // Mobile players drop constantly (calls, app switches, WiFi→cellular). The
    // match must outlive a disconnect and hold the slot open, so track who is
    // currently away rather than removing them from the session.
    this.disconnected = new Map();  // playerId -> { since:number }
  }

  /**
   * Mark a player as dropped. The session keeps their slot, hero pick, and team.
   * @returns {boolean} true if this player belongs to the session.
   */
  markDisconnected(playerId) {
    if (!this.allPlayerIds().includes(playerId)) return false;
    this.disconnected.set(playerId, { since: Date.now() });
    return true;
  }

  /**
   * Reinstate a returning player.
   * @returns {null | object} rejoin payload, or null if they aren't in this session.
   */
  rejoin(playerId) {
    if (!this.allPlayerIds().includes(playerId)) return null;
    this.disconnected.delete(playerId);
    return {
      sessionId: this.id,
      phase: this.phase,
      team: this.teamOf(playerId),
      hero: this.picks[playerId] || null,
      picks: this.picks,
      descriptor: this.descriptor,
    };
  }

  isDisconnected(playerId) { return this.disconnected.has(playerId); }

  /** Seconds a player has been away (0 if connected). */
  awaySeconds(playerId) {
    const d = this.disconnected.get(playerId);
    return d ? Math.floor((Date.now() - d.since) / 1000) : 0;
  }

  allPlayerIds() {
    return [0, 1].flatMap((t) => this.descriptor.teams[t].players.map((p) => p.playerId));
  }

  teamOf(playerId) {
    return this.descriptor.teams[0].players.some((p) => p.playerId === playerId) ? 0 : 1;
  }

  pickHero(playerId, hero) {
    if (this.phase !== 'champion_select') return false;
    // No mirror picks within a single team (classic draft rule).
    const team = this.teamOf(playerId);
    const taken = this.descriptor.teams[team].players
      .map((p) => this.picks[p.playerId])
      .filter(Boolean);
    if (taken.includes(hero)) return false;
    this.picks[playerId] = hero;
    return true;
  }

  markReady(playerId) {
    this.ready.add(playerId);
    // A player who dropped during champion select must not block the lobby
    // forever — they keep their slot and reconnect into the live match instead.
    // (Their hero may be null; the game server assigns a default on join.)
    const blocking = this.allPlayerIds().filter(
      (id) => !this.ready.has(id) && !this.disconnected.has(id)
    );
    if (blocking.length === 0) this.phase = 'in_game';
    return this.phase;
  }

  /**
   * Reconcile a finished match reported by the game server.
   * @param {object} result
   *   { winningTeam, durationSec, participants:[{ playerId, team, hero, role,
   *     kills, deaths, assists, neonEarned, corruptionPeak }] }
   */
  async recordResult(result) {
    const avg = (t) => this.descriptor.teams[t].avgMmr;
    const mmrA = avg(0), mmrB = avg(1);

    return tx(async (client) => {
      const { rows } = await client.query(
        `INSERT INTO match_history (ended_at, duration_sec, winning_team, queue)
         VALUES (now(), $1, $2, $3) RETURNING id`,
        [result.durationSec, result.winningTeam, this.descriptor.queue || 'ranked']
      );
      const matchId = rows[0].id;

      for (const p of result.participants) {
        const won = p.team === result.winningTeam;
        const enemyAvg = p.team === 0 ? mmrB : mmrA;
        const ownAvg = p.team === 0 ? mmrA : mmrB;
        const delta = computeDelta(ownAvg, enemyAvg, won);

        await client.query(
          `INSERT INTO match_participants
             (match_id, player_id, team, hero, role, kills, deaths, assists,
              neon_earned, corruption_peak, mmr_delta, won)
           VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12)`,
          [matchId, p.playerId, p.team, p.hero, p.role || null, p.kills, p.deaths,
           p.assists, p.neonEarned || 0, p.corruptionPeak || 0, delta, won]
        );

        // Ranked stats + MMR
        await client.query(
          `UPDATE player_stats
              SET mmr = GREATEST(0, mmr + $2),
                  wins = wins + $3, losses = losses + $4, games = games + 1,
                  win_streak = CASE WHEN $3 = 1 THEN win_streak + 1 ELSE 0 END,
                  updated_at = now()
            WHERE player_id = $1`,
          [p.playerId, delta, won ? 1 : 0, won ? 0 : 1]
        );

        // Per-hero mastery
        const masteryGain = 100 + p.kills * 8 + p.assists * 4 + (won ? 50 : 0);
        // mastery_lvl must derive from the CUMULATIVE total, not this match's gain.
        // masteryLevel(pts) = max(1, floor(sqrt(pts/100)) + 1), mirrored in SQL so
        // the level recomputes correctly against the post-update points.
        await client.query(
          `INSERT INTO champion_mastery (player_id, hero, mastery_pts, mastery_lvl, games, wins)
           VALUES ($1,$2,$3,$4,1,$5)
           ON CONFLICT (player_id, hero) DO UPDATE
             SET mastery_pts = champion_mastery.mastery_pts + $3,
                 mastery_lvl = GREATEST(1, FLOOR(SQRT((champion_mastery.mastery_pts + $3) / 100.0)) + 1),
                 games = champion_mastery.games + 1,
                 wins = champion_mastery.wins + $5`,
          [p.playerId, p.hero, masteryGain, masteryLevel(masteryGain), won ? 1 : 0]
        );

        // Battle-pass XP (cosmetic progression)
        await client.query(
          `INSERT INTO battle_pass (player_id, season, tier, xp)
           VALUES ($1, 1, 0, $2)
           ON CONFLICT (player_id, season) DO UPDATE
             SET xp = battle_pass.xp + $2`,
          [p.playerId, 200 + (won ? 100 : 0)]
        );
      }

      return matchId;
    });
  }
}
