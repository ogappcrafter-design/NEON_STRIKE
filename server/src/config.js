// server/src/config.js
// Centralized environment configuration. Loaded once and shared.
import dotenv from 'dotenv';
dotenv.config();

const int = (v, d) => (v === undefined ? d : parseInt(v, 10));

export const config = {
  port: int(process.env.PORT, 8080),
  env: process.env.NODE_ENV || 'development',

  databaseUrl: process.env.DATABASE_URL || 'postgresql://neon:neon@localhost:5432/neon_strike',
  redisUrl: process.env.REDIS_URL || 'redis://localhost:6379',

  jwtSecret: process.env.JWT_SECRET || 'dev-insecure-secret-change-me',
  jwtExpiresIn: process.env.JWT_EXPIRES_IN || '7d',

  teamSize: int(process.env.TEAM_SIZE, 5),
  mmrStart: int(process.env.MMR_START, 1200),
  queueTickMs: int(process.env.QUEUE_TICK_MS, 2000),
};

export const isProd = config.env === 'production';
