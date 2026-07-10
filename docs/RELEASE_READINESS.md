# NEON STRIKE — Release Readiness

Living checklist of what is done, what is verified, and what remains before a
production launch. Updated as work lands.

Legend: ✅ done & verified · 🟡 done, needs Unity-editor verification · ⬜ not started · 🎨 art-dependent

---

## 1. What is complete

### Backend (Node.js) — ✅ runs and is tested
- Express REST API: register/login (JWT + bcrypt), profile, leaderboard, match
  history, mastery, friends. All async handlers are error-safe.
- Socket.io real-time: matchmaking queue, champion select (draft rules), ready
  state machine, lobby chat, trusted result submission.
- Redis-backed matchmaking with wait-widened MMR tolerance; snake-draft team
  balancing; preference-based role assignment.
- PostgreSQL schema + migrations + seed; result reconciliation writes match
  history, MMR (Elo), ranked stats, per-hero mastery, and battle-pass XP in one
  transaction.
- Production hardening: validated fail-fast config, helmet, rate limiting,
  structured pino logging, `/health` (db + cache probes), graceful shutdown,
  multi-stage Dockerfile, docker-compose full stack.
- **Tests: 14/14 passing** (`npm test`). Boot-verified: health, 404, async
  error path (returns 500 JSON, no hang), and input validation all behave.

### Game code (Unity C#) — 🟡 complete, compiles in-editor pending
- 21 Season-1 hero kits + ColtRaines (future) — server-authoritative NGO.
- Core systems: BaseHero (damage/heal/mitigation incl. the buff
  damage-reduction layer), BuffManager, StatusEffectSystem, CorruptionSystem,
  NeonCurrency, TeamManager.
- Map (THE CHANNEL), minions + spawner, towers/inhibitors/nexus, vision +
  wards, neutral objectives, map events.
- Movement/attack/camera (playable), bots, champion select, items + shop,
  full HUD, menus, audio, networking, test harness.
- CI: Server CI (build + tests + docker image) green; Unity CI gated on
  `UNITY_LICENSE` secret.

### Art — 🎨 15/21 hero splashes in; 3D pending
- 15 Season-1 splashes normalized to 1280×818. Pending: Chompy, Non, Oracle,
  Siren, Static, Widget.
- 3D asset folders + Git LFS wiring ready (`Assets/Art/**`).

---

## 2. Editor-phase tasks (require the Unity editor / a running client)

These need a Unity install to do safely — they involve scene assembly, prefab
wiring, NavMesh baking, and compile/codegen verification that cannot be done
headless in this environment.

### 2.1 First-open assembly — 🟡 (see `docs/UNITY_SETUP.md`)
- Verify the asmdef references resolve on first open.
- Build the map scene: terrain/lanes, spawn points matching `TheChannel.cs`,
  bake NavMesh.
- Author prefabs: heroes (model + `<Hero>Hero` + `NetworkObject` + required
  components), minions, structures, wards, VFX. Register hero prefabs in
  `NeonNetworkManager.heroPrefabs` (name = hero name).
- Run the item seeder: menu **NEON STRIKE ▸ Seed Starter Items**.
- Wire the 3D models (as uploaded) to their hero prefabs.
- Wire ColtRaines' prefab when his model ships (kit already implemented).

### 2.2 Kill attribution for ability damage — ⬜ PRIORITY correctness fix
**Symptom:** gold / XP / kill-count credit only tracks correctly for tower and
minion damage. Hero **ability** kills mis-attribute, because kits call
`target.TakeDamageServerRpc(amount, type)` directly and never set
`BaseHero.lastDamageSource` (only `IDamageable.ApplyDamage` does). `Die()` then
reports a stale/zero source to `GameManager.OnHeroKilled`.

**Fix recipe (do in-editor so NGO codegen + context resolve):**
1. Add an optional source to the RPC:
   `TakeDamageServerRpc(float amount, DamageType type = DamageType.Physical, ulong sourceClientId = ulong.MaxValue)`
   and set `lastDamageSource = sourceClientId` when it isn't the sentinel.
2. Add a helper on `BaseHero`:
   `protected void DealDamage(BaseHero target, float amount, DamageType type) => target.TakeDamageServerRpc(amount, type, OwnerClientId);`
3. Migrate the ~107 ability call sites across the 21 kits to pass the caster's
   `OwnerClientId` (or use the helper). **Watch the ownership subtlety:** pet /
   deployable damage sources (e.g. Widget's `SentryTurret`, Static's battery)
   must credit the *owning hero*, not the deployable's own `OwnerClientId`
   (which may be the server, client 0). Thread the owner's id into those.
4. Compile and playtest a kill from each of a few kits; confirm the kill feed
   and gold credit the right player.

### 2.3 Damage-reduction balance pass — 🟡
The `BuffType.ArmorBonus` damage-reduction / shield channel is now actually
applied to mitigation (previously it was silently cosmetic). This buffs every
hero that grants DR/shields (Lumen, Sunday, Prism, Void, BaddieBratty, etc.).
Do a balance review of those ~11 kits' effective tankiness now that the buffs
work; retune magnitudes if needed. The channel is clamped to −0.75..0.90 so no
single value can produce literal immortality.

### 2.4 Client integration — ⬜
- Point the client shell at the backend (`/api` + socket) and run the
  register → login → queue → champion-select → match flow end-to-end.
- Wire the dedicated-server `result:submit` with a server key (today it shares
  the player auth handshake — fine for dev, lock down for prod).

---

## 3. Content backlog

- 🎨 Remaining Season-1 splashes: Chompy, Non, Oracle, Siren, Static, Widget.
- 🎨 3D hero models (upload to `Assets/Art/Heroes/Models/<Hero>/`).
- 🎨 Map / structure / minion / VFX 3D art.
- ⬜ ColtRaines: decide final lane/faction placement (currently provisional
  Wildcards / THE REMNANT) and add to the playable roster when shipping.

---

## 4. Quick verification commands

```bash
# Backend
cd server && npm ci && npm test            # 14/14
docker compose up --build                  # full stack (db + redis + server)
curl localhost:8080/health                 # {"status":"ok",...} once up

# Backend syntax (all modules)
cd server && for f in $(find src -name '*.js'); do node --check "$f"; done
```
