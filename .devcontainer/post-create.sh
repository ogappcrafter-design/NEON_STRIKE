#!/usr/bin/env bash
# Runs once when the Codespace is created: install backend deps and apply DB
# migrations (waiting for Postgres to accept connections first).
set -e
cd "$(dirname "$0")/../server"

echo "==> Installing backend dependencies"
npm install

echo "==> Waiting for Postgres"
for i in $(seq 1 30); do
  if node -e "import('pg').then(({default:pg})=>new pg.Client({connectionString:process.env.DATABASE_URL}).connect().then(c=>c.end()).then(()=>process.exit(0)).catch(()=>process.exit(1)))" 2>/dev/null; then
    echo "    Postgres is ready"; break
  fi
  sleep 2
done

echo "==> Applying migrations"
npm run migrate || echo "    (migrate skipped — run 'npm run migrate' in server/ once DB is up)"

echo "==> Done. Start the server with:  cd server && npm run dev"
