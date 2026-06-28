// server/src/auth/auth.js
// JWT issuing/verification + password hashing + Express middleware.
import jwt from 'jsonwebtoken';
import bcrypt from 'bcryptjs';
import { config } from '../config.js';

export const hashPassword = (plain) => bcrypt.hash(plain, 10);
export const verifyPassword = (plain, hash) => bcrypt.compare(plain, hash);

export function signToken(player) {
  return jwt.sign(
    { sub: player.id, username: player.username },
    config.jwtSecret,
    { expiresIn: config.jwtExpiresIn }
  );
}

export function verifyToken(token) {
  try {
    return jwt.verify(token, config.jwtSecret);
  } catch {
    return null;
  }
}

/** Express middleware — requires a valid Bearer token; sets req.player. */
export function requireAuth(req, res, next) {
  const header = req.headers.authorization || '';
  const token = header.startsWith('Bearer ') ? header.slice(7) : null;
  const payload = token && verifyToken(token);
  if (!payload) return res.status(401).json({ error: 'unauthorized' });
  req.player = { id: payload.sub, username: payload.username };
  next();
}

/** Socket.io middleware — authenticates the handshake. */
export function socketAuth(socket, next) {
  const token = socket.handshake.auth?.token;
  const payload = token && verifyToken(token);
  if (!payload) return next(new Error('unauthorized'));
  socket.player = { id: payload.sub, username: payload.username };
  next();
}
