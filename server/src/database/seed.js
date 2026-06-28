// server/src/database/seed.js
// Idempotent dev seed: a handful of test accounts with ranked stats so you can
// log in and exercise matchmaking immediately. Safe to run repeatedly.
//   npm run seed
import bcrypt from 'bcryptjs';
import { pool } from './db.js';
import { config } from '../config.js';

const ACCOUNTS = [
  { username: 'kuro',      email: 'kuro@neon.test',    mmr: 1450 },
  { username: 'bratty',    email: 'bratty@neon.test',  mmr: 1600 },
  { username: 'lullaby',   email: 'lullaby@neon.test', mmr: 1320 },
  { username: 'nana',      email: 'nana@neon.test',    mmr: 1780 },
  { username: 'bubbles',   email: 'bubbles@neon.test', mmr: 1210 },
  { username: 'void',      email: 'void@neon.test',    mmr: 2050 },
];
const PASSWORD = 'neonstrike1';   // dev only

async function run() {
  const hash = await bcrypt.hash(PASSWORD, 10);
  for (const a of ACCOUNTS) {
    const { rows } = await pool.query(
      `INSERT INTO players (username, email, password_hash, display_name)
       VALUES ($1,$2,$3,$1)
       ON CONFLICT (username) DO NOTHING
       RETURNING id`,
      [a.username, a.email, hash]
    );
    const id = rows[0]?.id
      || (await pool.query('SELECT id FROM players WHERE username=$1', [a.username])).rows[0]?.id;
    if (!id) continue;
    await pool.query(
      `INSERT INTO player_stats (player_id, mmr) VALUES ($1,$2)
       ON CONFLICT (player_id) DO UPDATE SET mmr = EXCLUDED.mmr`,
      [id, a.mmr ?? config.mmrStart]
    );
    console.log(`seeded ${a.username} (mmr ${a.mmr})`);
  }
  console.log(`\nDone. Log in with any username above / password "${PASSWORD}".`);
  await pool.end();
}

run().catch((e) => { console.error('seed failed:', e.message); process.exit(1); });
