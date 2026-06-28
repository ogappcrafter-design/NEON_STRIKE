// server/src/index.js
// NEON STRIKE backend entry point. Wires Express (REST), Socket.io (real-time),
// PostgreSQL, Redis, and the matchmaking queue into one HTTP server.
import http from 'node:http';
import express from 'express';
import cors from 'cors';
import rateLimit from 'express-rate-limit';
import { Server as SocketServer } from 'socket.io';

import { config } from './config.js';
import { router } from './api/routes.js';
import { registerGameSocket } from './sockets/GameSocket.js';
import { MatchmakingQueue } from './matchmaking/MatchmakingQueue.js';
import { pool } from './database/db.js';
import { redis } from './cache/redis.js';

const app = express();
app.use(cors());
app.use(express.json());
app.use(rateLimit({ windowMs: 60_000, max: 120 }));

app.get('/health', async (_req, res) => {
  let db = 'down', cache = 'down';
  try { await pool.query('SELECT 1'); db = 'up'; } catch {}
  try { await redis.ping(); cache = 'up'; } catch {}
  res.json({ status: 'ok', db, cache, env: config.env });
});

app.use('/api', router);

const server = http.createServer(app);
const io = new SocketServer(server, { cors: { origin: '*' } });

const queue = new MatchmakingQueue({ name: 'ranked' });
registerGameSocket(io, { queue });
queue.start();

server.listen(config.port, () => {
  console.log(`[neon-strike] listening on :${config.port} (${config.env})`);
});

// Graceful shutdown
for (const sig of ['SIGINT', 'SIGTERM']) {
  process.on(sig, async () => {
    console.log(`\n[neon-strike] ${sig} — shutting down`);
    queue.stop();
    io.close();
    server.close();
    await pool.end().catch(() => {});
    await redis.quit().catch(() => {});
    process.exit(0);
  });
}
