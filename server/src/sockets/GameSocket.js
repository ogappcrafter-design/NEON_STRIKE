// server/src/sockets/GameSocket.js
// Socket.io real-time layer: matchmaking queue, champion select, readiness,
// lobby chat, and the authoritative game server's result submission.
//
// Client events:  queue:join, queue:leave, select:pick, select:ready, chat:lobby
// Server events:  queue:status, match:found, select:update, match:start, chat:lobby
// Game-server:    result:submit  (trusted dedicated server reports final score)
import { socketAuth } from '../auth/auth.js';
import { gameState } from '../game/GameStateManager.js';
import { setPresence } from '../cache/redis.js';
import { one } from '../database/db.js';
import { config } from '../config.js';
import { logger } from '../logger.js';

export function registerGameSocket(io, { queue }) {
  io.use(socketAuth);

  // When matchmaking forms a lobby, notify every matched player.
  queue.onMatch = (descriptor) => {
    const session = gameState.create(descriptor);
    for (const pid of session.allPlayerIds()) {
      io.to(`user:${pid}`).emit('match:found', {
        sessionId: session.id,
        team: session.teamOf(pid),
      });
    }
  };

  io.on('connection', (socket) => {
    const { id: playerId } = socket.player;
    socket.join(`user:${playerId}`);
    setPresence(playerId, 'online');

    socket.on('queue:join', async ({ prefs } = {}) => {
      // MMR is authoritative — read it from the DB, never trust the client.
      const stats = await one('SELECT mmr FROM player_stats WHERE player_id=$1', [playerId])
        .catch(() => null);
      const mmr = stats?.mmr ?? config.mmrStart;
      const safePrefs = Array.isArray(prefs) ? prefs.slice(0, 5) : [];
      await queue.enqueue(playerId, mmr, safePrefs);
      socket.emit('queue:status', { state: 'queued', mmr });
    });

    socket.on('queue:leave', async () => {
      await queue.dequeue(playerId);
      socket.emit('queue:status', { state: 'left' });
    });

    socket.on('select:pick', ({ sessionId, hero }) => {
      const s = gameState.get(sessionId);
      if (!s) return;
      if (s.pickHero(playerId, hero))
        broadcastSession(io, s, 'select:update', { picks: s.picks });
    });

    socket.on('select:ready', ({ sessionId }) => {
      const s = gameState.get(sessionId);
      if (!s) return;
      const phase = s.markReady(playerId);
      broadcastSession(io, s, 'select:update', { ready: [...s.ready], phase });
      if (phase === 'in_game')
        broadcastSession(io, s, 'match:start', { sessionId, descriptor: s.descriptor, picks: s.picks });
    });

    socket.on('chat:lobby', ({ sessionId, text }) => {
      const s = gameState.get(sessionId);
      if (!s || !s.allPlayerIds().includes(playerId)) return;
      broadcastSession(io, s, 'chat:lobby', { from: socket.player.username, text: String(text).slice(0, 300) });
    });

    // Trusted dedicated-server result submission. In production this socket is
    // authenticated with a server key; here it shares the auth handshake.
    socket.on('result:submit', async ({ sessionId, result }, ack) => {
      const s = gameState.get(sessionId);
      if (!s) return ack?.({ ok: false, error: 'unknown session' });
      try {
        const matchId = await s.recordResult(result);
        await gameState.end(sessionId);
        ack?.({ ok: true, matchId });
      } catch (e) {
        logger.error({ err: e }, 'result: reconcile failed');
        ack?.({ ok: false, error: 'reconcile failed' });
      }
    });

    // ── Reconnect ─────────────────────────────────────────────────────────
    // Mobile clients drop constantly. On reconnect the client asks to be put
    // back into whatever match it belongs to; the session held the slot.
    socket.on('session:rejoin', ({ sessionId } = {}, ack) => {
      const s = sessionId ? gameState.get(sessionId) : gameState.findByPlayer(playerId);
      if (!s) return ack?.({ ok: false, error: 'no active session' });
      const payload = s.rejoin(playerId);
      if (!payload) return ack?.({ ok: false, error: 'not in this session' });

      setPresence(playerId, 'in_game');
      ack?.({ ok: true, ...payload });
      // Tell the rest of the lobby the player is back.
      broadcastSession(io, s, 'session:player_returned', { playerId });
    });

    socket.on('disconnect', async () => {
      await queue.dequeue(playerId).catch(() => {});
      // Preserve an in-progress match slot instead of dropping the player.
      const s = gameState.findByPlayer(playerId);
      if (s && s.markDisconnected(playerId)) {
        broadcastSession(io, s, 'session:player_dropped', { playerId });
        await setPresence(playerId, 'reconnecting', 180);
      } else {
        await setPresence(playerId, 'offline', 10);
      }
    });
  });
}

function broadcastSession(io, session, event, payload) {
  for (const pid of session.allPlayerIds())
    io.to(`user:${pid}`).emit(event, payload);
}
