# NEON STRIKE — Android / Mobile Setup

Everything needed to take the project from "Unity code that compiles" to a
shippable Android MOBA: control scheme, HUD assembly, build configuration,
performance tiers, netcode/hosting, and the Play Store requirements.

Companion docs: `UNITY_SETUP.md` (general project assembly),
`RELEASE_READINESS.md` (launch checklist).

---

## 1. How a mobile MOBA actually has to work

A MOBA on a phone is not a PC MOBA with smaller buttons. Four constraints drive
every decision below.

| Constraint | Consequence |
|---|---|
| **Two thumbs, no cursor** | Click-to-move and precise click-targeting are impossible. Movement becomes a joystick; targeting becomes assisted/automatic. |
| **Screen real estate is the hand** | Thumbs cover the bottom corners. Controls live there; information lives up top. |
| **Unstable networks** | Cellular hand-offs, calls, and backgrounding drop the socket constantly. Reconnection is a core feature, not an error path. |
| **Thermal + battery budget** | The device throttles after ~10 minutes. A stable 30–60 fps beats a peak frame rate that collapses mid-teamfight. |

### 1.1 Control scheme (implemented)

Modelled on the conventions the genre converged on (Wild Rift / Mobile Legends):

- **Left thumb — virtual joystick** (`VirtualJoystick.cs`)
  Floating by default: the ring re-centres wherever the thumb lands, because
  thumbs never land in exactly the same place. Direct steering, *not*
  click-to-path — `MovementController.SteerServerRpc` bypasses NavMesh pathing
  while the stick is held.
- **Right thumb — ability buttons** (`AbilityTouchButton.cs`)
  - Quick tap → cast at the auto-acquired target.
  - Press-and-drag → aim indicator follows the thumb; release to cast.
  - Drag back onto the button → **cancel** (no cooldown burned). This is the
    single most-requested mobile MOBA affordance.
  Thumb travel maps to cast range, so a ~140px drag covers the full range.
- **Attack button + target priority** (`TouchHeroInput.cs`, `TargetSelector.cs`)
  Auto-acquires by priority — lowest-HP enemy **hero**, else lowest-HP
  **minion** (last-hitting), else **structure**. The player can lock the
  priority, which is how mobile MOBAs let you last-hit or dive a tower without
  precise touch.
- **Camera** (`MobileCameraInput.cs`) — pinch to zoom, one-finger drag to peek,
  auto-recentres on the hero after ~1.2 s. Never leave the camera where it was
  dragged: on a phone the player's thumbs are busy and a stranded camera gets
  them killed.

### 1.2 Latency: why prediction is required here

**Netcode for GameObjects has no built-in client-side prediction.** With a pure
server-authoritative loop, every joystick movement costs a full round-trip
before the hero visibly moves — fine on LAN, unplayable on a 120 ms cellular
connection.

`TouchHeroInput` implements the standard mitigation ("controlled desync"):

1. The owner moves its own `CharacterController` **immediately** on thumb input.
2. Intent is streamed to the server at a fixed **15 Hz** (not per-frame — an RPC
   per frame floods a mobile uplink), and only when the direction meaningfully
   changed.
3. The server remains authoritative; remote clients see the server's result via
   `NetworkTransform`.
4. Server-side intent **auto-expires** (`steerLinger`, 0.35 s). This is the
   safety property that matters on mobile: if the client goes silent mid-stride,
   the hero stops instead of walking into the enemy base.

> Combat is deliberately **not** predicted. Damage, casts, and CC stay
> server-only so the game can't be spoofed by a modified client — the correct
> trade for a competitive MOBA.

---

## 2. Building the mobile HUD

Create one `Canvas` (Screen Space – Overlay, **Canvas Scaler → Scale With Screen
Size**, reference `1080×2340`ish landscape, Match = 0.5).

```
MobileHUD (Canvas)
├─ SafeArea            (RectTransform driven by Screen.safeArea — notches/cutouts)
│  ├─ TopBar           scoreboard, timer, KDA
│  ├─ Minimap          (tap → MobileCameraInput.PeekAt)
│  ├─ JoystickZone     ← VirtualJoystick   (lower-LEFT quadrant, Image alpha 0)
│  │   ├─ Ring
│  │   └─ Knob
│  ├─ AbilityCluster   (lower-RIGHT)
│  │   ├─ AttackButton     → TouchHeroInput.OnAttackPressed
│  │   ├─ AbilityQ         ← AbilityTouchButton (slot 0)
│  │   ├─ AbilityW         ← AbilityTouchButton (slot 1)
│  │   ├─ AbilityE         ← AbilityTouchButton (slot 2)
│  │   └─ AbilityR         ← AbilityTouchButton (slot 3)
│  ├─ PriorityToggle   → TouchHeroInput.CycleTargetPriority
│  ├─ ShopButton / ScoreboardButton / SurrenderButton
│  └─ ReconnectBanner  (subscribe to ReconnectManager.OnStateChanged)
```

Wiring notes:
- The **JoystickZone** must be a stretched `Image` with alpha 0 and
  *Raycast Target ON* — it's the touch surface, not decoration. Make it large
  (roughly the lower-left quadrant); a small stick is the #1 mobile control complaint.
- Set each `AbilityTouchButton.castRange` to that ability's real range so the
  aim indicator matches the actual cast.
- Assign `aimIndicator` a world-space ground decal (line / cone / circle per
  ability shape).
- **Safe area is mandatory** — Android cutouts and gesture bars will otherwise
  eat the ability buttons. Drive the SafeArea rect from `Screen.safeArea`.
- Enable Unity's **Enhanced Touch** or keep `Input.touchCount` (used here); do
  not mix the legacy and new Input System in one build without setting
  *Active Input Handling* to **Both**.

### 2.1 Scene bootstrap objects

| Object | Component | Notes |
|---|---|---|
| `PerformanceBootstrap` | `MobilePerformance` | First scene; `DontDestroyOnLoad`. |
| `ReconnectBootstrap` | `ReconnectManager` | First scene; `DontDestroyOnLoad`. |
| `GameManager` | `GameManager` + `SurrenderVote` | Match scene, server-authoritative. |
| `Main Camera` | `MobaCamera` + `MobileCameraInput` | Match scene. |
| Hero prefab | `TouchHeroInput` (+ existing `HeroInput` for editor/desktop) | Both can coexist; `TouchHeroInput` self-disables for non-owners. |

---

## 3. Android build configuration

### 3.1 Player Settings

| Setting | Value | Why |
|---|---|---|
| **Scripting Backend** | **IL2CPP** | Required for 64-bit; also faster. |
| **Target Architectures** | **ARM64** (ARMv7 optional) | Google Play requires 64-bit. |
| **Target API Level** | **36 (Android 16)** | See §3.3 — required for new/updated apps from **31 Aug 2026**. |
| **Minimum API Level** | 24–26 (Android 7.0–8.0) | Covers the low-end install base a MOBA depends on. |
| **Orientation** | Landscape Left + Right | MOBA standard. |
| **Graphics API** | Vulkan **then** OpenGLES3 | Vulkan first, GLES3 fallback for old devices. |
| **Color Space** | Linear | Requires GLES3/Vulkan; correct lighting. |
| **Managed Stripping** | Low/Medium | High can strip NGO/reflection paths — test before shipping. |
| **Optimized Frame Pacing** | ON | Smooths frame delivery — very visible on mobile. |
| **Multithreaded Rendering** | ON | |
| **Split Application Binary** | ON (if not using Play Asset Delivery) | |

> ⚠️ `BaseHero.GetCooldownRatio` resolves per-hero cooldown accessors via
> **reflection**, which the IL2CPP stripper cannot see. `Assets/link.xml` is
> committed and preserves the `NeonStrike` and `Unity.Netcode.Runtime`
> assemblies to prevent this. **Do not delete it** — without it a release build
> silently drops those methods and every ability renders as permanently off
> cooldown, a bug that appears only on device, never in the editor.

### 3.2 Render pipeline

Use **URP** with a mobile renderer:
- Disable HDR and MSAA on Low/Minimal tiers; MSAA 2× at most on High.
- One real-time shadow-casting light (the sun). Everything else baked.
- `MobilePerformance` sets resolution scale via `Screen.SetResolution`; if you
  use a URP asset per tier, also set `UniversalRenderPipelineAsset.renderScale`
  and swap the asset in `Apply()`.
- Draw calls and overdraw dominate mobile GPU cost (they're bandwidth-bound, not
  compute-bound) — atlas the UI, use the SRP Batcher, and keep transparent
  overdraw (VFX!) tight. A MOBA's ability VFX is the usual overdraw offender.

### 3.3 Google Play requirements (current as of Aug 2026)

- **Target API level 36 (Android 16)** is required for new apps and updates from
  **31 August 2026**; an extension to **1 November 2026** can be requested.
  Existing apps must target at least API 35 to stay available to new users.
- **Android App Bundle (`.aab`)** is the required publishing format —
  `Build Settings ▸ Build App Bundle (Google Play)`.
- **Play App Signing** is required.
- **64-bit** native code required (hence IL2CPP + ARM64).
- Complete the **Data safety** form (this game collects account + gameplay data
  and uses network access), and a privacy policy URL is mandatory.

Build:
```
Build Settings ▸ Android ▸ Switch Platform
  ✔ Build App Bundle (Google Play)
  Player Settings ▸ Publishing Settings ▸ keystore (keep it out of git!)
Build → neon-strike.aab → Play Console internal testing track
```

### 3.4 Permissions

Only `INTERNET` / `ACCESS_NETWORK_STATE` are needed. Unity may add more —
audit the merged manifest and strip anything unused; needless permissions cost
installs and trip Play review.

---

## 4. Performance & device tiers

`MobilePerformance.cs` classifies the device from RAM / cores / shader level and
applies a tier:

| Tier | Target FPS | Render scale | Shadows | Typical device |
|---|---|---|---|---|
| Ultra | 60 | 1.00 | All, 45 m | Flagship, 8 GB+ |
| High | 60 | 1.00 | All, 35 m | Recent upper-mid |
| Medium | 60 | 0.85 | Hard only, 25 m | Mainstream |
| Low | 30 | 0.75 | Hard only | Budget |
| Minimal | 30 | 0.65 | Off | Very low-end |

It also watches real frame times and **steps down a tier** after ~6 s of
sustained overrun, recovering after ~30 s of comfortable frames. This is the
practical thermal-throttling signal available across Android versions (the
`PowerManager` thermal API only exists from Android 12). Deliberately
conservative: a stable 60 on Medium beats an unstable 45 on High.

The player can override the tier in Settings — auto-detection is a default, not
a verdict. Wire `SettingsMenu` to `MobilePerformance.SetTierManual` /
`SetAutoDetect`.

**Targets to hold:** ≤ 40 draw calls for the HUD, < 100 k tris on screen in a
teamfight, and ~35 % frame idle time so the SoC can cool.

---

## 5. Networking & hosting

### 5.1 Topology

Use **dedicated servers**, not host-migration/relay-on-a-phone. A player-hosted
MOBA on a phone means the host's thermal throttling becomes everyone's lag, and
the host can trivially cheat. The Unity **dedicated server build target** runs
the same `GameManager` scene headless.

```
Android client ──HTTPS──▶ backend (REST: accounts, profile, leaderboard)
       │
       └────WebSocket──▶ backend (queue, champion select, chat, results)
                              │  forms lobby → writes session to Redis
                              ▼
                     Unity dedicated server (authoritative match)
                              │  result:submit
                              ▼
                        backend → PostgreSQL
```

### 5.2 Latency budget

| Region strategy | Target RTT |
|---|---|
| Same-region dedicated servers | < 60 ms |
| Acceptable | < 120 ms |
| Degraded (predict harder, widen hitboxes) | 120–200 ms |

Deploy game servers per region and route players by measured ping, not by
GeoIP alone. Matchmaking should prefer a tight ping band over a tight MMR band
past a certain wait — a laggy fair match feels worse than a smooth uneven one.

### 5.3 Reconnection (implemented)

- **Client** — `ReconnectManager.cs`: exponential backoff + jitter (never a
  tight retry loop; that drains battery and hammers a struggling server),
  handles Android background/foreground via `OnApplicationPause`, exposes state
  for a "Reconnecting… (2/6)" banner, gives up cleanly to the menu.
- **Server** — `GameSession` keeps a `disconnected` map: a dropped player
  **keeps their slot, team, and hero pick**. `session:rejoin` restores them.
  A player who drops during champion select **cannot deadlock the ready gate**
  (they're skipped, and reconnect into the live match).

### 5.4 Bandwidth

Mobile data is metered and uplink is weak. Keep to:
- Steer intent at 15 Hz (already), not per-frame.
- `NetworkTransform` send rates tuned down for minions (they're numerous and
  low-stakes) versus heroes.
- No per-frame RPC in any hero kit.

---

## 6. Mobile-specific gameplay

- **Match length** — target 12–18 minutes. `SurrenderVote` unlocks at 15 min by
  default; shorten with `earliestCallTime` if matches run short.
- **Surrender** (`SurrenderVote.cs`) — 4/5 of the team; disconnected teammates
  count as *yes*, since being down a player is exactly when a team wants out.
- **AFK / reconnect** — the match continues; the slot is held.
- **Session interruption** — assume every match will be backgrounded at least
  once. Never tie match state to `Application.isFocused`.

---

## 7. Pre-launch checklist

- [ ] Test on a **real low-end device**, not just the editor or a flagship.
- [ ] Play a full match on **cellular**, then deliberately: take a call,
      background the app, toggle airplane mode, switch WiFi→cellular.
- [ ] Verify the safe area on a notched/cutout device and a gesture-nav device.
- [ ] Confirm ability buttons are reachable one-handed on a ~6.7" screen.
- [ ] Profile a 5v5 teamfight — the worst-case frame, not the average.
- [ ] Run 20 minutes continuously and confirm the adaptive tier steps down
      rather than stuttering.
- [ ] Check battery drain over a full match.
- [ ] Verify the AAB installs from the Play internal-testing track.
- [ ] Confirm reflection-dependent cooldowns survive your stripping level.
