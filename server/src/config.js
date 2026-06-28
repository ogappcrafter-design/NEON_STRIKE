// server/src/config.js
// Centralized environment configuration with fail-fast validation. In
// production we refuse to boot on missing/insecure settings rather than start
// in a broken or unsafe state.
import dotenv from 'dotenv';
dotenv.config();

const int = (v, d) => (v === undefined ? d : parseInt(v, 10));

const env = process.env.NODE_ENV || 'development';
const isProd = env === 'production';

const DEV_SECRET = 'dev-insecure-secret-change-me';

export const config = {
  port: int(process.env.PORT, 8080),
  env,

  databaseUrl: process.env.DATABASE_URL || 'postgresql://neon:neon@localhost:5432/neon_strike',
  redisUrl: process.env.REDIS_URL || 'redis://localhost:6379',

  jwtSecret: process.env.JWT_SECRET || DEV_SECRET,
  jwtExpiresIn: process.env.JWT_EXPIRES_IN || '7d',

  teamSize: int(process.env.TEAM_SIZE, 5),
  mmrStart: int(process.env.MMR_START, 1200),
  queueTickMs: int(process.env.QUEUE_TICK_MS, 2000),

  logLevel: process.env.LOG_LEVEL || (isProd ? 'info' : 'debug'),
  corsOrigin: process.env.CORS_ORIGIN || '*',
};

export { isProd };

/** Validate required settings. Throws (fail-fast) in production. */
export function validateConfig() {
  const errors = [];
  if (isProd) {
    if (!process.env.JWT_SECRET || config.jwtSecret === DEV_SECRET)
      errors.push('JWT_SECRET must be set to a strong value in production');
    if (config.jwtSecret.length < 24)
      errors.push('JWT_SECRET should be at least 24 characters');
    if (!process.env.DATABASE_URL) errors.push('DATABASE_URL must be set in production');
    if (!process.env.REDIS_URL) errors.push('REDIS_URL must be set in production');
    if (config.corsOrigin === '*')
      errors.push('CORS_ORIGIN should be locked to your client origin(s) in production');
  }
  if (errors.length) {
    throw new Error('Invalid configuration:\n  - ' + errors.join('\n  - '));
  }
}
