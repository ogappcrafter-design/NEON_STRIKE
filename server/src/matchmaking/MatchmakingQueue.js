// server/src/matchmaking/MatchmakingQueue.js
// Redis-backed matchmaking queue. Players enqueue with their MMR + role prefs;
// a periodic tick pulls the longest-waiting candidates and forms a balanced
// lobby when enough compatible players are available. MMR tolerance widens the
// longer a player waits, so queues always resolve.
import { redis, K, setPresence } from '../cache/redis.js';
import { createLobby } from './LobbyCreator.js';
import { config } from '../config.js';
import { logger } from '../logger.js';

export class MatchmakingQueue {
  constructor({ name = 'ranked', onMatch } = {}) {
    this.name = name;
    this.onMatch = onMatch;     // (session) => void
    this.timer = null;
  }

  async enqueue(playerId, mmr, prefs = []) {
    await redis.zadd(K.queue(this.name), Date.now(), playerId);
    await redis.hset(K.queueMeta(playerId), { mmr, prefs: JSON.stringify(prefs) });
    await setPresence(playerId, 'in_queue');
  }

  async dequeue(playerId) {
    await redis.zrem(K.queue(this.name), playerId);
    await redis.del(K.queueMeta(playerId));
    await setPresence(playerId, 'online');
  }

  start() {
    if (this.timer) return;
    this.timer = setInterval(() => this.tick().catch((e) => logger.error({ err: e }, 'mm: tick failed')), config.queueTickMs);
  }

  stop() { clearInterval(this.timer); this.timer = null; }

  async tick() {
    const need = config.teamSize * 2;
    // Oldest-first candidates.
    const ids = await redis.zrange(K.queue(this.name), 0, 50);
    if (ids.length < need) return;

    const now = Date.now();
    const candidates = [];
    for (const id of ids) {
      const meta = await redis.hgetall(K.queueMeta(id));
      if (!meta || meta.mmr === undefined) continue;
      const enqueuedAt = await redis.zscore(K.queue(this.name), id);
      candidates.push({
        playerId: id,
        mmr: parseInt(meta.mmr, 10),
        prefs: safeParse(meta.prefs),
        waited: now - Number(enqueuedAt),
      });
    }

    const group = this.selectBalancedGroup(candidates, need);
    if (!group) return;

    // Pull them out of the queue and form the lobby.
    for (const p of group) await this.dequeue(p.playerId);
    const session = createLobby(group);
    for (const p of group) await setPresence(p.playerId, 'in_game');
    this.onMatch?.(session);
  }

  /** Pick `need` players whose MMR spread fits a wait-widened tolerance. */
  selectBalancedGroup(candidates, need) {
    const sorted = [...candidates].sort((a, b) => a.mmr - b.mmr);
    for (let i = 0; i + need <= sorted.length; i++) {
      const window = sorted.slice(i, i + need);
      const spread = window[window.length - 1].mmr - window[0].mmr;
      // Tolerance starts at 150 and grows ~25 MMR per second waited (avg).
      const avgWait = window.reduce((s, p) => s + p.waited, 0) / window.length / 1000;
      const tolerance = 150 + avgWait * 25;
      if (spread <= tolerance) return window;
    }
    return null;
  }
}

function safeParse(s) { try { return JSON.parse(s); } catch { return []; } }
