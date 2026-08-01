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
  wards, neutral objectives.
- **Live map events** — the Strike Surge (recurring mid-match flood: map-wide
  true damage to Stage-0 heroes, amplified corruption gains for everyone,
  telegraphed with a warning + HUD countdown), plus Neon Blackout (vision),
  Corporate Lockdown (lane gates), Cathedral Migration (objective relocates).
- Movement/attack/camera (playable), bots, champion select, items + shop,
  full HUD, menus, audio, networking, test harness.
- CI: Server CI (build + tests + docker image) green; Unity CI gated on
  `UNITY_LICENSE` secret.

### Mobile / Android — 🟡 code complete, needs HUD assembly + device testing
See `docs/MOBILE_SETUP.md` for the full guide (controls, build config,
performance tiers, hosting, Play Store requirements).
- **Touch controls**: floating virtual joystick (direct steering), ability
  buttons with tap-cast / drag-to-aim / drag-back-to-cancel, auto-target attack
  button with priority cycling (heroes → minions → structures).
- **Latency**: NGO has no built-in client prediction, so the owner predicts its
  own movement locally while intent streams to the server at 15 Hz and
  auto-expires server-side (a dropped packet stops the hero rather than running
  it into the enemy base). Combat stays server-only — unspoofable.
- **Camera**: pinch-zoom, drag-peek with auto-recentre, minimap peek.
- **Performance**: 5 device tiers auto-detected from RAM/cores/shader level,
  with adaptive step-down on sustained frame-time overrun (the practical
  thermal signal below Android 12) and a player override.
- **Reconnection**: client backoff+jitter retry with Android background/resume
  handling; server holds the player's slot, team and hero pick, and a drop
  during champion select can no longer deadlock the ready gate.
- **Surrender**: networked 4/5 team vote, unlock timer, failed-vote cooldown;
  disconnected teammates count as yes.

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

### 2.4 Mobile HUD assembly + device testing — ⬜
The touch control *code* is done; the Canvas has to be built in the editor.
Follow `docs/MOBILE_SETUP.md` §2 (HUD hierarchy, safe-area rect, which
component goes on which object) and §7 (pre-launch checklist — test on a real
low-end device on cellular, take a call mid-match, background the app).
Android Player Settings (IL2CPP, ARM64, API 36, AAB, landscape) are in §3.

> ⚠️ If you raise Managed Stripping above Medium, add a `link.xml` preserving
> the hero assembly — `BaseHero.GetCooldownRatio` resolves each kit's cooldown
> accessors by reflection, and stripping them makes every ability read as
> permanently off cooldown.

### 2.5 Map-event scene wiring — 🟡
The Strike Surge, Blackout and corruption amplification are fully code-driven
and need no scene work. Two events need objects assigned in the editor:
- **Cathedral Migration** — fill `ObjectiveManager.fullCathedralMigrationPoints`
  with the alternate Full Cathedral sites (empty = migration disabled).
- **Corporate Lockdown** — author the lane gate objects and have them poll
  `MapEventManager.Instance.IsLockdownActive()` to open/close.
- Add the `StrikeSurgeHUD` widget to the match HUD (label + background) so the
  surge countdown is visible; a telegraphed event the player can't see is just
  unexplained damage.

### 2.6 Client integration — ⬜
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
