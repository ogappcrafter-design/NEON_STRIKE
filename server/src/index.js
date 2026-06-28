// server/src/index.js
// NEON STRIKE backend entry point. Wires Express (REST), Socket.io (real-time),
// PostgreSQL, Redis, and the matchmaking queue into one HTTP server — with
// production hardening: validated config, security headers, structured logging,
// and centralized error handling.
import http from 'node:http';
import express from 'express';
import cors from 'cors';
import helmet from 'helmet';
import rateLimit from 'express-rate-limit';
import pinoHttp from 'pino-http';
import { Server as SocketServer } from 'socket.io';

import { config, isProd, validateConfig } from './config.js';
import { logger } from './logger.js';
import { router } from './api/routes.js';
import { registerGameSocket } from './sockets/GameSocket.js';
import { MatchmakingQueue } from './matchmaking/MatchmakingQueue.js';
import { pool } from './database/db.js';
import { redis } from './cache/redis.js';

// Fail fast on misconfiguration before opening any sockets.
validateConfig();

const app = express();
app.set('trust proxy', 1);                       // behind a load balancer / proxy
app.use(helmet());                               // security headers
app.use(cors({ origin: config.corsOrigin }));
app.use(express.json({ limit: '64kb' }));
app.use(pinoHttp({ logger }));
app.use(rateLimit({ windowMs: 60_000, max: 120, standardHeaders: true, legacyHeaders: false }));

app.get('/health', async (_req, res) => {
  let db = 'down', cache = 'down';
  try { await pool.query('SELECT 1'); db = 'up'; } catch {}
  try { await redis.ping(); cache = 'up'; } catch {}
  const healthy = db === 'up' && cache === 'up';
  res.status(healthy ? 200 : 503).json({ status: healthy ? 'ok' : 'degraded', db, cache, env: config.env });
});

app.use('/api', router);

// 404 + centralized error handler (must be last).
app.use((_req, res) => res.status(404).json({ error: 'not found' }));
// eslint-disable-next-line no-unused-vars
app.use((err, req, res, _next) => {
  req.log?.error({ err }, 'request failed');
  res.status(err.status || 500).json({ error: isProd ? 'internal error' : String(err.message || err) });
});

const server = http.createServer(app);
const io = new SocketServer(server, { cors: { origin: config.corsOrigin } });

const queue = new MatchmakingQueue({ name: 'ranked' });
registerGameSocket(io, { queue });
queue.start();

server.listen(config.port, () => {
  logger.info({ port: config.port, env: config.env }, 'neon-strike backend listening');
});

// Surface unexpected failures instead of dying silently.
process.on('unhandledRejection', (reason) => logger.error({ reason }, 'unhandledRejection'));
process.on('uncaughtException', (err) => logger.error({ err }, 'uncaughtException'));

// Graceful shutdown.
for (const sig of ['SIGINT', 'SIGTERM']) {
  process.on(sig, async () => {
    logger.info({ sig }, 'shutting down');
    queue.stop();
    io.close();
    server.close();
    await pool.end().catch(() => {});
    await redis.quit().catch(() => {});
    process.exit(0);
  });
}
