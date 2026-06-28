# NEON STRIKE — Backend

Node.js 20 services for matchmaking, accounts, ranked/MMR, sessions, and the
real-time game socket. The **Unity dedicated server** runs the authoritative
match simulation; this backend handles everything around it and reconciles the
final result to PostgreSQL.

## Stack

- **Express** — REST API (`/api/*`)
- **Socket.io** — real-time: queue, champion select, lobby chat, result submit
- **PostgreSQL** (`pg`) — accounts, ranked, mastery, match history, cosmetics
- **Redis** (`ioredis`) — queues, live sessions, presence
- **JWT** (`jsonwebtoken` + `bcryptjs`) — auth

## Layout

```
server/src/
├── index.js              # entry: express + socket.io + queue
├── config.js             # env config
├── auth/auth.js          # JWT + bcrypt + middleware (HTTP & socket)
├── api/routes.js         # REST: auth, profile, leaderboard, matches, friends
├── sockets/GameSocket.js # queue / champion-select / chat / result:submit
├── matchmaking/
│   ├── MatchmakingQueue.js  # Redis queue, wait-widened MMR tolerance
│   ├── RankCalculator.js    # Elo delta + MMR→ladder (Strip…Cathedral)
│   ├── RoleAssigner.js      # 5 positions by preference
│   └── LobbyCreator.js      # balanced team split + session descriptor
├── game/
│   ├── GameSession.js       # match view + result reconciliation
│   └── GameStateManager.js  # active session registry
├── cache/redis.js
└── database/
    ├── db.js                # pg pool + helpers
    ├── migrate.js           # forward-only migration runner
    └── migrations/001_init.sql
```

## Running

```bash
cd server
cp .env.example .env        # fill in DATABASE_URL, REDIS_URL, JWT_SECRET
npm install
npm run migrate             # apply SQL migrations
npm start                   # or: npm run dev  (node --watch)
```

`GET /health` reports DB + cache connectivity.

## Match lifecycle

1. Client connects the socket (JWT handshake) and emits `queue:join`.
2. `MatchmakingQueue` forms a balanced 5v5 lobby → `match:found`.
3. Champion select over the socket (`select:pick` / `select:ready`) → `match:start`.
4. Players hand off to the Unity dedicated server (authoritative simulation).
5. The game server emits `result:submit`; `GameSession.recordResult` writes
   match history and updates MMR, ranked stats, mastery, and battle-pass XP in
   one transaction.

## Ranked ladder

`Unranked → Strip I–III → Junction I–III → Channel I–III → Architecture I–III →
Stage IV → Cathedral` (see `RankCalculator.mmrToRank`).

## Notes

- Economy is **cosmetics-only** (skins, emotes, wards, boosts, banners) — no
  pay-to-win; `inventory` + `battle_pass` tables back it.
- `result:submit` must be locked to the trusted dedicated server in production
  (server key / network policy); it currently shares the player auth handshake.

## Production / Docker

Run the **entire stack** (Postgres + Redis + server) with one command from the
repo root:

```bash
JWT_SECRET=$(openssl rand -hex 32) docker compose up --build
```

The server waits for healthy datastores, applies migrations, then starts on
**http://localhost:8080**. The image is a multi-stage build (`server/Dockerfile`)
that runs as a non-root user with a `/health` container healthcheck.

### Seed dev data

```bash
docker compose exec server npm run seed     # in the stack
# or, against a local DB:
cd server && npm run seed
```

Creates six test accounts (password `neonstrike1`) with ranked MMR so you can
log in and exercise matchmaking immediately.

### Production hardening built in

- **Fail-fast config** — `validateConfig()` refuses to boot in production
  without a strong `JWT_SECRET`, `DATABASE_URL`, `REDIS_URL`, and a locked
  `CORS_ORIGIN`.
- **Security headers** via `helmet`; CORS restricted by `CORS_ORIGIN`.
- **Structured logging** via `pino` (JSON in prod, pretty in dev) with secret
  redaction; HTTP request logs via `pino-http`.
- **Centralized error handling** + 404; `unhandledRejection` / `uncaughtException`
  surfaced; graceful shutdown on SIGINT/SIGTERM.
- **`/health`** returns 503 when DB or cache is down (load-balancer friendly).
- **Reproducible installs** via `package-lock.json` + `npm ci`.

### Deploy notes

The image listens on `$PORT` (default 8080) and is stateless — scale it
horizontally behind a load balancer; Redis holds shared queue/session/presence
state and Postgres holds durable data. Point `DATABASE_URL` / `REDIS_URL` at
managed instances and set `NODE_ENV=production`.
