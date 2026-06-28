// server/src/database/migrate.js
// Minimal forward-only migration runner. Applies every *.sql in migrations/
// in lexical order, tracking applied files in a _migrations table.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { pool } from './db.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const dir = path.join(__dirname, 'migrations');

async function run() {
  await pool.query(`CREATE TABLE IF NOT EXISTS _migrations (
    name TEXT PRIMARY KEY, applied_at TIMESTAMPTZ NOT NULL DEFAULT now())`);

  const applied = new Set(
    (await pool.query('SELECT name FROM _migrations')).rows.map((r) => r.name)
  );

  const files = fs.readdirSync(dir).filter((f) => f.endsWith('.sql')).sort();
  for (const f of files) {
    if (applied.has(f)) { console.log(`= skip ${f}`); continue; }
    const sql = fs.readFileSync(path.join(dir, f), 'utf8');
    console.log(`+ apply ${f}`);
    await pool.query('BEGIN');
    try {
      await pool.query(sql);
      await pool.query('INSERT INTO _migrations(name) VALUES ($1)', [f]);
      await pool.query('COMMIT');
    } catch (e) {
      await pool.query('ROLLBACK');
      console.error(`! failed ${f}:`, e.message);
      process.exit(1);
    }
  }
  console.log('migrations complete');
  await pool.end();
}

run();
