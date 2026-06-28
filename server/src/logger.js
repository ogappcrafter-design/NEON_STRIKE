// server/src/logger.js
// Structured logger (pino). Pretty output in development, JSON in production
// for log aggregators. Import { logger } anywhere; HTTP request logging is
// wired via pino-http in index.js.
import pino from 'pino';
import { config, isProd } from './config.js';

export const logger = pino({
  level: config.logLevel,
  ...(isProd
    ? {}
    : { transport: { target: 'pino-pretty', options: { colorize: true, translateTime: 'HH:MM:ss' } } }),
  redact: ['req.headers.authorization', 'password', '*.password', '*.password_hash'],
});
