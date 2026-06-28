// server/src/cache/redis.js
// Redis client (ioredis) + helpers for ephemeral state: live sessions,
// matchmaking queues, and presence. Anything that should vanish on restart.
import Redis from 'ioredis';
import { config } from '../config.js';

export const redis = new Redis(config.redisUrl, { maxRetriesPerRequest: 3, lazyConnect: false });

redis.on('error', (e) => console.error('[redis] error', e.message));
redis.on('connect', () => console.log('[redis] connected'));

// ── Keys ──────────────────────────────────────────────────────────────────
export const K = {
  queue: (name) => `mm:queue:${name}`,           // sorted set: member=playerId, score=enqueuedAt
  queueMeta: (playerId) => `mm:meta:${playerId}`,// hash: mmr, role, hero prefs
  session: (id) => `session:${id}`,              // hash: live game session
  presence: (playerId) => `presence:${playerId}`,// string: online | in_queue | in_game
};

export async function setPresence(playerId, state, ttl = 120) {
  await redis.set(K.presence(playerId), state, 'EX', ttl);
}

export async function getPresence(playerId) {
  return redis.get(K.presence(playerId));
}
