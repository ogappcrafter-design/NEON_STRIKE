# NEON STRIKE — Unity Assembly Guide

This is the paint-by-numbers wiring guide for turning the scripts in
`Assets/Scripts/` into a playable scene. It lists exactly which components go on
which prefab, which fields to assign, and the order to do it in.

> **Scope note.** Everything here is Editor work (scenes, prefabs, NavMesh, asset
> wiring) — it can't be scripted headlessly. The C# is done and compiles against
> these conventions. Field names below match the scripts verbatim.

Unity **2022.3 LTS**. Packages auto-resolve from `Packages/manifest.json` on
first open (Netcode for GameObjects, AI Navigation, uGUI + TextMeshPro,
Cinemachine, Input System, Addressables).

---

## 0. Project-wide setup (do this first)

### Layers (Edit ▸ Project Settings ▸ Tags and Layers)
Create these layers — several scripts use them as `LayerMask` fields:

| Layer | Used by |
|-------|---------|
| `Hero` | hero prefabs |
| `Minion` | minion prefabs |
| `Structure` | towers / nexus / inhibitor |
| `Ground` | walkable map mesh (AbilityBar raycast, click-move) |
| `Wall` | vertical surfaces (Lullaby's `WallRunController.wallLayers`) |
| `Objective` | neutral objectives, wards |

`Hero`, `Minion`, `Structure`, `Objective` are the **targetable** layers — build
one mask containing all four and assign it to every `targetableMask` /
`groundMask` field noted below.

### Physics
Heroes/minions/structures detect each other with `Physics.OverlapSphere` +
`GetComponentInParent<...>()`, so **every combat entity needs a Collider** (a
`CapsuleCollider` for units, `BoxCollider` for structures). Keep them on their
gameplay layers above.

---

## 1. NetworkManager

One GameObject in the **game scene**:

- `NetworkManager` (NGO)
- `UnityTransport`
- **Network Prefabs list** — register **every** spawnable networked prefab
  (all hero prefabs, Minion, Tower, Nexus, Inhibitor, Ward, NeutralObjective,
  SentryTurret). Do **not** set a *Player Prefab* — `NeonNetworkManager` spawns
  the per-hero player object itself.
- Enable **Connection Approval** (NeonNetworkManager registers the callback).

---

## 2. Hero prefab anatomy

Build one prefab per hero. Root GameObject components (✅ = auto-added by a
`[RequireComponent]`, just confirm it's there):

| Component | Notes |
|-----------|-------|
| `NetworkObject` | required; register in NetworkManager |
| `ClientNetworkTransform` *(or NetworkTransform)* | position/rotation sync; server-auth |
| `CharacterController` | heroes move via `GetComponent<CharacterController>().Move(...)` |
| `CapsuleCollider` | on `Hero` layer — needed for ability/aggro detection |
| `Animator` | several kits call `GetComponent<Animator>().SetTrigger(...)` |
| **`<Name>Hero`** (e.g. `BaddieBrattyHero`) | the kit; inherits `BaseHero` |
| `BuffManager` | ✅ RequireComponent(BaseHero) |
| `StatusEffectSystem` | ✅ RequireComponent(BaseHero) |
| `ItemInventory` | ✅ RequireComponent(BaseHero) — 6 item slots |
| `NeonCurrency` | recommended — kill gold / shop economy |
| `CorruptionSystem` | recommended — STRIKE stage; set **Starting Stage** per lore |
| `VoiceLineSystem` | optional — assign clip banks |

### Per-hero extra components & data
| Hero | Add component | Assign |
|------|---------------|--------|
| Baddie Bratty | `GriefMeter` ✅ (RequireComponent) | — |
| Lullaby | `WallRunController` ✅ (RequireComponent) | set `wallLayers` = Wall |
| Pockets | `WindbreakerInventory` | — |
| Widget | — | assign **`sentryPrefab`** (SentryTurret prefab) |
| Static | `PrenatalStrikeSystem` ✅ (RequireComponent StaticHero) | — |

### ScriptableObject ability data
Kits with a `public <Name>AbilityData data;` field (Bubbles, Chompy, Lumen,
Naught, Nine, Non, Oracle, Siren, Splice, Void) need their SO asset:

1. **Create ▸ NeonStrike ▸ Heroes ▸ `<Name>AbilityData`**
2. Tune values in the Inspector.
3. Drag the asset into the prefab's `data` field.

Kits **without** a `data` field (Baddie Bratty, Chef Kuro, Dr. Rot, Lullaby,
Nana, Sunday, Widget, Widow Eight) expose their stats as inline Inspector
fields — no SO needed.

> **Known gap — locomotion.** The kits implement ability movement (dashes,
> charges) but there is no generic *walk* controller yet. Add a small
> `MovementController` (click-to-move on the `Ground` layer, or WASD) that calls
> `CharacterController.Move` on the owning client/server. The `AbilityBar`
> already handles Q/W/E/R input.

---

## 3. Other networked prefabs

**Minion** (`Assets/Scripts/Minions/Minion.cs`)
- `NetworkObject`, `NetworkTransform`, `NavMeshAgent` ✅, `CapsuleCollider` (Minion layer)
- Set `type`, `maxHealth`, `attackDamage`, rewards; `targetableMask` = all targetable layers
- Make three variants or set `type` per spawn: Melee / Caster / Siege

**Tower / Nexus / Inhibitor** (`Assets/Scripts/Structures/`)
- `NetworkObject`, `BoxCollider` (Structure layer)
- Set `team`, `maxHealth`, `armor`, `magicResist`
- **Tower**: `attackRange`, `attackDamage`, `tier`, `targetableMask`
- **Nexus**: `nexusName` (“The Mainframe” for Strip, “The Signal Tower” for
  Architecture), optionally `requiresInhibitorsDown` + `guardingInhibitors[]`
- **Inhibitor**: `lane`, `respawnTime`

**Ward** (`WardSystem`) — `NetworkObject`, small `Collider` (Objective layer),
`team`, `lifetime`.

**NeutralObjective** — `NetworkObject`, `Collider` (Objective layer),
`maxHealth`. Prefab per objective kind (or reuse and let `Initialize` set kind).

**SentryTurret** — `NetworkObject`, `Collider`. Assigned to Widget; spawned and
`Initialize()`-d by `WidgetHero`.

---

## 4. Item assets

1. **Create ▸ NEON STRIKE ▸ Item Data** for each item; fill flat + percent stats,
   `cost`, `tab` (Acquisition / The Market).
2. **Create ▸ NEON STRIKE ▸ Item Database**; drag every `ItemData` into `items`.
3. Assign that database to **`ShopManager.database`** and
   **`ShopUIController.database`**.

---

## 5. Scene manager objects

Add these as **NetworkObject** GameObjects in the game scene (each is a
server-authoritative singleton):

| GameObject | Component | Assign in Inspector |
|------------|-----------|---------------------|
| `GameManager` | `GameManager` | — (auto singleton) |
| `TeamManager` | `TeamManager` | — |
| `MinionSpawner` | `MinionSpawner` | melee/caster/siege prefabs; **lanes[]** (per lane: strip & architecture spawn Transforms + waypoint Transform arrays) |
| `ObjectiveManager` | `ObjectiveManager` | **objectives[]** (kind, prefab, spawnPoint, firstSpawnTime, respawnTime per MAP DESIGN times) |
| `MapEventManager` | `MapEventManager` | cadence values (defaults match design: Strike Surge 7 min) |
| `VisionManager` | `VisionManager` | vision radii |
| `ShopManager` | `ShopManager` | `database`, `stripFountain`, `architectureFountain` |
| `MatchBootstrap` | `MatchBootstrap` | `expectedPlayers` (10), `preGameCountdown` |

Plus one **non-networked** GameObject:

| `NeonNetworkManager` | `NeonNetworkManager` | `networkManager` ref; **heroPrefabs[]** (heroName → prefab, name must match `BaseHero.HeroName` = class name minus “Hero”); `stripSpawns[]` / `architectureSpawns[]` fountain points |
| `AudioManager` | `AudioManager` | two music `AudioSource`s (A/B for crossfade) |

### Objective spawn times (from MAP DESIGN)
| kind | firstSpawnTime | respawnTime |
|------|----------------|-------------|
| `DistributionPoint` | 210 (3:30) | 180 |
| `CathedralSignal` | 300 (5:00) | 360 |
| `ExtractionPoint` | 480 (8:00) | 0 (one-time) |
| `FullCathedral` | 1200 (20:00) | 0 |

---

## 6. Map — THE STRIP

1. Lay out geometry (~**980×980** units). Architecture base top-right, Strip
   base bottom-left.
2. **The Channel** (liquid-STRIKE river): a GameObject with a **trigger**
   `Collider` covering the riverbed + `TheChannel` component (30 dmg/s default).
3. Place **fountains** (spawn points) at each base; wire to `NeonNetworkManager`
   spawn arrays and `ShopManager` fountains.
4. Place **towers, inhibitors, nexus** along the three lanes per team.
5. Lay **minion waypoint** Transforms down each lane (Strip→Architecture path and
   the reverse); assign to `MinionSpawner.lanes[]`.
6. **Bake NavMesh** (Window ▸ AI ▸ Navigation, or the AI Navigation package):
   minions need it to path. Match the agent radius to the Minion prefab's
   `NavMeshAgent`.
7. Set `Minimap.worldMin` / `worldSize` to your map bounds (default 0,0 / 980,980).

---

## 7. UI Canvas (game HUD)

One `Canvas` (Screen Space – Overlay). Use `NeonPalette` colors. Add:

- **`HUDController`** — assign `resourceBars`, `abilityBar`, `buffTray`, and the
  header `TMP_Text`s (clock, score, neon, level, corruption).
- **`ResourceBars`** — HP/MP/XP `Image` fills (Image Type = **Filled**) + texts.
- **`AbilityBar`** — 4 `Slot`s (Q/W/E/R): each an icon `Image`, a radial
  cooldown `Image` (Filled), a `keyHint` text, and the `KeyCode`. Set `cam` +
  `groundMask` = Ground.
- **`BuffTray`** — stun/root/silence indicator `Image`s.
- **`KillFeed`** — `content` RectTransform + an entry `TMP_Text` prefab.
- **`Minimap`** — `mapRect`, a blip `Image` prefab, `diamondOrientation` on.
- **`ScoreboardController`** — `panel`, two column Transforms, a row `TMP_Text`
  prefab (hold **Tab**).
- **`ShopUIController`** + **`ShopEntry`** prefab — `database`, list content,
  neon text (toggle **P**).
- **`EndGameController`** — `panel`, result + subtitle texts.

> The HUD auto-finds the local hero each frame (`HUDUtil.LocalHero`), so no manual
> hero reference is needed — it binds once the player object spawns.

### Ability bar cooldown sweep (optional polish)
`BaseHero.GetCooldownRatio(slot)` returns 0 by default. To drive the radial
sweep, override it per kit to return that kit's existing
`GetQ/W/E/RCooldownRatio()` by slot. One-line override per hero; purely visual.

---

## 8. Champion Select (separate scene/canvas)

- **`ChampionSelectController`** — fill `roster` (21 heroes, name + portrait),
  `gridContent`, a portrait `Button` prefab, `splashPreview`, `lockInButton`.
- Portraits/splashes: `Assets/Art/Heroes/Splash/<Hero>.png` (the 4 normalized
  arts are in already; rest are pending the 3D pass — see
  `Assets/Art/Heroes/hero_art_manifest.json`).
- **Family Bond easter egg**: add a `UILineRenderer` and call
  `RenderFamilyBond(portraitA, portraitB, line)` when a bonded pair lands on one
  team (gold connector).
- Wire `onHeroLocked` to your transport bridge that sends the pick to the backend
  (`select:pick` / `select:ready` socket events) — see `server/README.md`.

---

## 9. Boot / connection flow

1. Backend forms the lobby (`MatchmakingQueue` → `LobbyCreator`) and runs
   champion select over Socket.io.
2. On `match:start`, players connect to the dedicated game server.
3. Feed the roster to **`NeonNetworkManager.LoadSession(...)`** as
   `(clientId, team, heroName)` tuples **before** clients connect, so each is
   spawned as the right hero on the right team at the right fountain.
4. `MatchBootstrap` waits for `expectedPlayers`, runs the countdown, then calls
   `GameManager.StartMatch()` → state `InGame` → minion waves, objectives, and
   map events begin.
5. On Nexus destruction, `Nexus.OnDestroyed` → `GameManager.EndMatch(winner)` →
   `EndGameController` shows the result. The game server emits `result:submit`
   to the backend, which reconciles MMR/stats/mastery.

---

## 10. Validation checklist

- [ ] Every spawnable prefab is in the NetworkManager Network Prefabs list
- [ ] Hero prefabs: NetworkObject + NetworkTransform + CharacterController +
      Collider on `Hero` layer + the kit + (auto) BuffManager/StatusEffect/Inventory
- [ ] SO `data` assigned on every kit that has a `data` field
- [ ] `targetableMask` / `groundMask` / `wallLayers` set on Tower, Minion,
      AbilityBar, WallRunController
- [ ] NavMesh baked; Minion `NavMeshAgent` radius matches
- [ ] Manager singletons present (Game/Team/Minion/Objective/MapEvent/Vision/Shop/
      Bootstrap) + NeonNetworkManager + AudioManager
- [ ] ItemDatabase built and assigned to ShopManager + ShopUIController
- [ ] Fountains wired to NeonNetworkManager spawns + ShopManager
- [ ] The Channel trigger covers the river
- [ ] HUD canvas widgets assigned; champion-select roster filled

---

## Architecture recap

- **Server-authoritative**: all damage/heal/CC/cooldowns resolve via `[ServerRpc]`;
  clients read `NetworkVariable`s for HUD/VFX. Never trust client state.
- **Foundation**: `Assets/Scripts/Core/` (BaseHero, BuffManager,
  StatusEffectSystem, CorruptionSystem, NeonCurrency, TeamManager, IDamageable).
- **Backend**: `server/` — matchmaking, accounts, sessions, result reconciliation
  (`server/README.md`).

---

## 11. Player control (movement, attack, camera)

Heroes are now fully controllable. Add these to the **hero prefab** (alongside
the components in §2):

| Component | Notes |
|-----------|-------|
| `MovementController` | ✅ RequireComponent(CharacterController). Server-authoritative NavMesh steering. |
| `AutoAttackController` | ✅ RequireComponent(MovementController). Set `ranged` + optional `projectilePrefab` (an `AutoAttackProjectile` prefab) per hero. |
| `HeroInput` | owner-only input. Set `cam`, `groundMask` = Ground, `targetableMask` = all targetable layers. |

**Important:** use a **server-authoritative `NetworkTransform`** on heroes (not
`ClientNetworkTransform`) — the server owns position now.

Controls: **right-click** ground = move, **right-click** enemy = attack,
**A + click** = attack-move, **S** = stop, **Q/W/E/R** = abilities.

**Camera:** put `MobaCamera` on the Main Camera — it follows the local hero with
scroll-zoom (and optional WASD/edge pan when `lockedToHero` is off).

**Ability-bar cooldowns** now light up automatically: `BaseHero.GetCooldownRatio`
resolves each kit's `GetQ/W/E/RCooldownRatio()`/`...Percent()` via reflection — no
per-hero wiring needed.

> A baked **NavMesh** is required for pathing; without one, movement falls back to
> straight-line steering (fine for an open greybox).

---

## 12. Local playtest — bots, no backend (fastest way to press Play)

For quick iteration you don't need the matchmaking backend or champion select.
Use **`TestMatchHarness`** (`Assets/Scripts/Testing/`) — an on-screen IMGUI menu
that hosts a solo match filled with AI bots.

Setup (once):
1. Add an empty GameObject `TestHarness` in the game scene → add `TestMatchHarness`.
2. Fill **`heroes[]`** (name + hero prefab) — at least one; add several for bot variety.
3. Assign **`stripSpawns[]`** / **`architectureSpawns[]`** (your fountains). If left
   empty it falls back to opposite corners of a flat greybox.
4. Make sure the scene has the manager singletons (§5) and a `NetworkManager`
   with all hero prefabs registered (§1).

> Use **either** `TestMatchHarness` **or** `NeonNetworkManager` in a scene, not
> both — they each spawn player objects. Harness = local testing; NeonNetwork
> Manager = the real backend/lobby flow.

Play:
- Press **Play** → pick a hero with ◀▶, set bots-per-team, choose your side →
  **HOST**. You spawn as your hero; both teams fill with `HeroBotController` bots;
  the match starts. Move with right-click, fight the enemy team, push to their
  Nexus.
- A second machine/editor can **Join as Client** (enter the host IP) — the host
  auto-spawns them a hero on the smaller team.

**Bots** (`Assets/Scripts/AI/HeroBotController.cs`) run server-side: push the
lane, engage the nearest enemy (chase + auto-attack + abilities), and retreat
home when low. They're added to bot heroes automatically by the harness.

---

## 13. Champion select (in-client, no backend)

`ChampionSelectManager` (`Assets/Scripts/Game/`) runs a host-authoritative pick
phase over Netcode — no backend socket needed.

1. Put it on a **NetworkObject** in the champion-select (or game) scene.
2. Fill **`roster`** (heroName + prefab), **`stripSpawns`/`architectureSpawns`**,
   `teamSize`, `selectDuration`.
3. Start networking elsewhere (menu Play / a launcher). On spawn it seats every
   connected player, fills the rest with **bots that auto-pick + lock**, and when
   all are locked (or the timer ends) it spawns everyone and calls
   `GameManager.StartMatch()`.

A built-in IMGUI picker means it works with **zero UI wiring**; bind the polished
`ChampionSelectController` later. Use **either** this **or** `TestMatchHarness`
(harness = instant bot match; this = with a pick phase).

---

## 14. Tests & assembly definitions

The project now uses assembly definitions so Unity tests can reference game code:
- `Assets/Scripts/NeonStrike.asmdef` — runtime game assembly
- `Assets/Scripts/Editor/NeonStrike.Editor.asmdef` — editor tools (ItemSeeder)
- `Assets/Tests/EditMode/NeonStrike.EditModeTests.asmdef` — EditMode tests

> **Verify on first open (one-time):** the runtime asmdef references
> `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `Unity.TextMeshPro`,
> `UnityEngine.UI`. If Unity flags a missing reference (package assembly names can
> vary by version), open `NeonStrike.asmdef` in the Inspector and re-add it from
> the list — the code itself is unchanged.

Run **EditMode tests** via Window ▸ General ▸ Test Runner. `DamageCalculatorTests`
covers the core mitigation/heal math.

**Backend tests** run automatically in CI (`server/tests/*.test.js`, `npm test`)
and cover the rank ladder, Elo, and role assignment.
