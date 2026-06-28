// server/src/game/GameStateManager.js
// In-memory registry of active GameSessions, keyed by session id. Sessions are
// created when matchmaking forms a lobby and removed once the result is
// reconciled. (Redis holds the durable session descriptor for game-server
// pickup; this tracks the live, in-process objects the socket layer talks to.)
import { GameSession } from './GameSession.js';
import { redis, K } from '../cache/redis.js';

class GameStateManager {
  constructor() {
    this.sessions = new Map(); // id -> GameSession
  }

  create(descriptor) {
    const session = new GameSession(descriptor);
    this.sessions.set(session.id, session);
    return session;
  }

  get(id) { return this.sessions.get(id); }

  find(predicate) {
    for (const s of this.sessions.values()) if (predicate(s)) return s;
    return null;
  }

  findByPlayer(playerId) {
    return this.find((s) => s.allPlayerIds().includes(playerId));
  }

  async end(id) {
    this.sessions.delete(id);
    await redis.del(K.session(id));
  }
}

export const gameState = new GameStateManager();
