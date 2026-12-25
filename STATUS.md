# WE WHO REMAIN — Build Status (Nov 28, 2026)

## Bottom line
**The whole codebase compiles with zero errors**, checked against a stand-in for Unity 2022 + Netcode
for GameObjects (100 game scripts + the editor tool, ~19,800 lines, all 50 heroes). It also passes a Netcode
rules check on all 214 network calls. This is the first time this code has ever been compiled.

**Compiling ≠ playtested.** Nobody has pressed Play yet, because there's no Unity here. Expect a round
of feel/balance bugs on laptop day. Compile errors and network-rule violations should be gone.

---

## What's in the zip

| Folder | What |
|---|---|
| `Scripts/Hero` | BaseHero (canonical), HeroController, StatusEffectSystem, CorruptionSystem, AbilitySystem |
| `Scripts/Heroes` | **50 heroes, one file each** + 21 ability-data assets + support scripts (Grief Meter, Sentry Turret, Wall Run, Windbreaker) |
| `Scripts/Core` | TeamManager, GameManager, RespawnSystem, NeonCurrency, MatchSpawner (hero select + bots), Camera, Joystick, Projectiles |
| `Scripts/AI` | **Minion + MinionSpawner** (new), **BotBrain** (new) |
| `Scripts/Combat` | Targeting: one system so heroes, minions, towers, nexus, camps and Cathedral can all hit each other |
| `Scripts/Objectives` | Structural Nodes, Nexus, Jungle Camps, Cathedral Signal, Lullaby / Kuro / Nana / Data Node / Supply Drop |
| `Scripts/Systems` | BuffManager, **ItemDatabase (20-item Black Market)**, Shop, Prenatal STRIKE system |
| `Scripts/UI` | HUD, touch controls (tap = quick cast, drag = aim, hold = attack), launcher, screen effects |
| `Scripts/Audio` | **MusicManager**: 3-state adaptive score, bar-synced |
| `Scripts/Editor` | **NeonStrikeSetup**: one click builds the entire playable greybox |

---

## Real bugs fixed (these would have broken the game)

1. **Teams were never used.** Every hero checked "different *player*" instead of "different *team*". Heals hit enemies, AoE hit teammates. Rewired 169 checks to `IsEnemy()` / `IsAlly()`.
2. **Hosting would break abilities.** 101 ability methods were Server RPCs that require ownership. When the host runs a match, every remote player's abilities would throw "Only the owner can invoke…". Abilities now go through one `CastAbilityServerRpc`.
3. **No kill credit.** 192 damage calls didn't say who dealt them, so kills paid no Neon and no XP. Now they all credit the attacker.
4. **Overlapping stuns/roots cancelled early.** A 1 s stun ending would wipe a 2 s stun. Rewrote StatusEffectSystem with expiry timers.
5. **3 competing BaseHero versions + an unsaved 4th** that the newer heroes expected (leveling, damage types, abilityPower, teamId). Merged into one.
6. **Echo Null's ultimate and Nine's dice wouldn't compile** (illegal `return`/`yield` inside the wrong method types).
7. **Nine's "near death"** only triggered at *exactly* ≤1 HP left, so it almost never fired. It's now a real once-per-life cheat death.
8. **Baddie Bratty / Widow Eight / Naught / Void / Nine damage intercepts** were dead code (methods that hid the real one and were never called). They now use a proper `ModifyIncomingDamage` hook.
9. **Shop purchases added corruption *points* instead of Corruption *Debt***, so The Break could never trigger from items.
10. **Respawn teleport didn't work** (it moved the transform under an active CharacterController, which snaps it back).
11. **Towers ignored minions**, and minions only attacked heroes (no towers, no nexus). Both rebuilt.
12. **Movement wasn't synced to other players at all.** Now it's server-authoritative input + NetworkTransform.
13. Squashed lines from PDF copies (Pockets, Sunday, Nana Blessed, Nine data) repaired.

## New systems (didn't exist before)
Hero leveling 1–18 + XP · basic attacks · armor / magic resist / cooldown reduction · lane minions + waves ·
tower ramp-up on divers · Structural Node → minion empowerment · hero select + spawning · bots ·
kill feed + toasts · blind/damage screen effects · 20-item Black Market · adaptive music · one-click setup.

---

## Known gaps (honest list)

- **Tutorial, mandatory + brief (Dec 20):** FIND MATCH / TRAINING / LOCK IN start Dr. Rot's tutorial until it's done (`FrontEnd.TutorialGate`); no skip (a STUCK? MOVE ON button appears after 90 s on one task); ends back at the menu (`EndScreen.ReturnToMenu`, not on autopilot). New lessons: same speed for everyone (boots only), quick-tap vs drag-aim with pink lock-on (`AbilityButton.AimedReleases`), mana cost + cooldown, tower rules (minions first, champion-aggro, stacking shots), The Channel + STRIKE Surge (guide ring on the river, clock highlight), Emerald Blade. No full match or nexus kill needed.
- **STRIKE doses (Dec 21, Kayla's "Forbidden Protocols" sheet; replaces my four Dec 20 items):** six consumables in the STRIKE tab, each through the dark StrikeWarning screen (HOLD TO INJECT / SWALLOW / INHALE / SNAP IT): Heart-Breaker 350 (+75 ATK, 30% lifesteal 60 s; -25% max HP until death), Echo Chamber 380 (+120 AP, no cooldowns 8 s; 10 HP/s, minimap blurred until death), Blackout 400 (CC immune, +100 armor/resist 12 s; 5% current HP/s, healing -50%), The Last Memory 350 (+80 AP, 25% CDR 90 s; -15% max HP until death), Ozone Choke 320 (+70% speed on top of boots, slow immune 20 s; 15 HP/s, -25% base regen until death), Crushed Grace 390 (+35% lifesteal, +50 ATK, +150 HP 45 s; 5% current HP/s until a kill or assist). `Systems/StrikeDose.cs` runs them on the server (drains never take the last HP; until-death costs paid back on death; same dose again refreshes, price paid again; lifesteal = physical damage, hooked in BaseHero.ApplyDamage + Targeting.Hit). HUD countdown chips under ATK/DEF; minimap blur in MinimapUI. Each adds 20 Corruption + 10 Debt. Icons cut from her sheet (Resources/Items/strike_*.png). Can't buy one while dead. CI: `STRIKE DOSES:` line.
- **GROAN, late boss (Dec 23):** Kayla's scrap robot at (-6, 6) beside mid lane, wakes 12:00, 9000 HP, respawns after 6 min. Walks (2.6 m/s, 5 m leash). Slam: warning ring, lands after 1 s, 4 m, 150 damage + 40% slow. Claw every 9 s at whoever is 4.5-11 m away: warning ring, 0.9 s, 90 damage, 0.8 s stun and a drag. Under 35% HP: 35% faster, furnace burns red. Kill: team +30% damage and +50 armor/resist for 3 min, killer gets the Extraction Charge. Bots don't fight bosses yet.
- **Title screen (Dec 23):** Kayla's We Who Remain art, animated by `UI/TitleGlass.cs` + `Resources/FrontEnd/TitleCore.cginc`. Preview outside Unity with `tools/ui/title_preview.py`; art prep in `tools/ui/title_art.py`.
- **RUBBLE, mid-game boss (Dec 21):** Kayla's armored cyber-rat (Meshy, 355k -> 24k tris, her 13 clips: Idle/Spin/Block/Dead/Jump used, turned to face forward, kept in place, feet on the floor). Pit at (11,-11) by The Channel, equal distance from both bases, gold ring. Empty until 8:00 (banner "RUBBLE STIRS" at 7:30, "RUBBLE HAS WOKEN" at 8:00, leaps in), 4200 HP, spin hits everyone within 4.2 m for 85, killer's whole team gets +25% damage, +40 armor/resist for 2:30 (own buff ids, stacks with camp buffs), 240-280 Neon, 320 XP, STRIKE exposure; back 5:00 later with the same warnings. JungleCamp fields: firstSpawnAt, hpOverride, damageOverride, aoeRadius, hitDelay, announce, buffId. Tutorial mentions him. CI wakes him early: `RUBBLE ASLEEP / AWAKE / KILL` lines.
- **SIGNAL STAG removed (Dec 23):** the Mech Deer's licence bans its files from public repos, and this repo is public. The Plague Rat covers the Maintenance Level attack camp until Kayla sends a replacement.
- **UI from Kayla's sci-fi kit + glass health bars (Dec 21):** kit art (Ultra-Knight pack2, free commercial use) turned into white tintable sprites in Resources/UI/Kit (tools/ui/make_kit.py; imported by NeonStrikeSetup.ConfigureKit). Every glass panel and rim now has the kit's cut corners (top-left small, bottom-right big), a hairline light along the top and bright corner brackets (NeonStyle). Buttons from NeonUi.Button, the main-menu PLAY (green), nav tabs (blue), FIND MATCH and the HUD SHOP (gold, cart icon) use the kit's slanted button; the in-match menu button is the kit's round button with the list icon; toasts sit on the kit ribbon. HUD top-left: kit profile frame with your portrait + glass level plate, HP (ticks every 250, damage trail) / mana / corruption / debt glass tubes beside it, Neon under them. Over-head bars (WorldBars): glass tubes (dark glass track, liquid fill with a specular band, pale damage trail that holds 0.4 s then drains, ticks every 250 HP on heroes and Rubble, every 1000 on nexuses, gloss, rim in the bar colour), a thin mana tube under heroes, cut-corner level plate. New CI step "UI screenshots": editor with software OpenGL under xvfb runs Editor/CIShots.cs (title, menu, mode, heroes, HUD, shop, match menu, STRIKE warning, HUD with minions) and uploads the PNGs to the ci-shots release.
- **Mid lane base exits unblocked (Dec 21, Kayla: nothing, not even minions, could come out of the mid entrance):** the top and bottom lanes' inner walls ran right up to the mouth of mid at both bases, leaving a ~2 m slot. ArenaWalls now keeps each lane's walk from its nexus to the lane (+4 m in) clear for the lane width + 2 m each side (9 pieces left out; build log "Lane walls: N pieces left out"). CI: MID LANE MINIONS (waves out of both bases) and MID EXIT PATH (NavMesh path from each base to the middle). Also: over-head bars hide by the camera's own size (they vanished in CI shots), HP ticks every 250/500/1000 by max HP.
- **Google Play prep (Dec 21):** package ID is now **com.floatskyward.wewhoremain** (renamed with the game, Dec 23) (company FloatSkyward), chosen before the first Play upload because Play locks it forever. Target API pinned to 36 (Android 16; Play requires it of new apps since Aug 31, 2026). The cloud APK was checked: targetSdk 36, all arm64 libs 16 KB-aligned, debug-signed (Play needs her own upload key, made in Keystore Manager and kept outside the repo). .gitignore blocks keystores and symbols zips. LAPTOP_DAY.md rewritten for the real project: GitHub Desktop clone of phone-build, Unity 2022.3.62f3, Build Everything, keystore, .aab, internal testing.
- **Tutorial shop step (Dec 21, Kayla: the text box covered the shop so you couldn't see the boots):** while the shop is open on that step, Dr. Rot's box and the objective hide; a slim chip in the shop header's empty middle + the ring walk you through SPEED tab → a pair of boots → BUY. Closing the shop without buying brings the box back. CI shots 10–12 show it.
- **River clear of rocks (Dec 21, Kayla: a rock wall cut through the STRIKE river):** walls now test their whole 9 m x 3 m footprint against both river branches (the main Channel, 7 m half-width, and the painting's pink branch up to mid, 4.5 m). Three mid-lane wall pieces over the pink branch are left out; jungle rock (30,-8) now lies along the east bank; (30,16) and (-16,-30) removed. CI: RIVER CLEAR sweeps both branches for wall colliders (expect 0). BAR note logs where the hero's bar lands.
- **New app icon (Dec 21, Kayla's spec):** white background; big dark-blue "STRIKE" in original jagged lightning lettering (the I is a bolt) with a neon-green border; 3D rounded frame running dark blue into dark purple. Generated by tools/icon/make_icon.py. Adaptive foreground is sized so the frame fits a circle mask; new icon_round.png for round launchers; icon_play_512.png is for the Play Console listing.
- **New jungle monsters (Dec 20):** EMERALD BLADE (Kayla's Spinosaurus, 310k -> 28k tris, glow map from its cyan spines) replaces the Iron Rhino as the Maintenance Level boss; SHOGUN UNIT (her cyber samurai, katana moved into the hand, palette texture) replaces the Scrap Spider. Neither came animated: six clips each authored in Blender by script (`tools/creatures/`). Boss camp moved 2.4 m off the (-30,28) jungle wall so the 5.4 m dino doesn't clip it.
- **Map decor + skyline (Dec 20):** `Editor/MapDecor.cs`. 39 hand-placed pieces (street lamps beside the outer lanes coloured by the painting under them, base beacons, containment console at the Emerald Blade, deployment pad under the SHOGUN, STRIKE canisters by the Plague Rat, supply crates at the Supply Drop, access terminal on the Mainframe plateau, vault door in the north wall, Dead Zone crystals). Each spot is checked against lanes, river, camps, zones, bases and every collider, nudged up to 3 m or skipped (build log: `[WE WHO REMAIN] Decor`). Props are solid (hidden carving boxes). Outside the border: 14 buildings from Kayla's low-poly city (cyan lights, pink on the Strip side, dark by the Dead Zone) on a dark street plane; none on the south edge (behind the camera). Converters: `tools/props/blend2prop.py` (Blender: texture / palette / flat-colour modes), `bake_lowpoly.py` for AI meshes with shredded UVs. Sources: Glyph Cities sampler (AI, licence: use in games), Girafe Industrial Control Terminal (standard licence), SciFi Props Free Pack (AI, free use), Tech kit crates, Kayla's low-poly city. Not usable as-is: EchosFromTheDeep (Unreal .uasset), the Godot-only VFX/interaction packs, the Midnight Alley PDF (a write-up, no files).
- **Sound packs (Dec 20):** 25 clips cut from Kayla's Basic Spell Impacts (fire/ice/water/lightning) and Lentikula's Sci-Fi Weapon SFX (CC0) via `tools/sfx_pack3.py`. Ranged minions fire laser pews (`minion_shot` x3), siege a rifle blast (`siege_shot` x2); Prism attack/Q/E/R, Widow E, Naught E/R and Kuro E got their own sounds (picked up by the existing HeroSfx chains); `status_burn` plays when anyone catches fire; `surge_strike` x4 cracks with the river lightning and the surge slam; `channel_splash` x3 when a champion wades into The Channel (server RPC, 1.5 s per-hero cooldown). Spell-impact pack had no licence file: confirm where it came from before a store release.
- **More effects (Dec 20):** 7 effects from Kayla's green-screen clips (`tools/fx_from_clips.py`, keyed, premultiplied):
  SmokePuff (deaths, blinks, minion poofs), Portal (recall arrival, respawn, Oracle E, Naught W), NovaBurst + Flare (every
  ultimate; Flare also on level up and Prism Q), FireLaser (Nine Q), CartoonBolt (Prism Q, surge), ElectricArc (Widow W
  tether, arcs along the surging river). `NeonFX.PlayBeam` stretches an effect between two points (laser, tethers).
- **STRIKE Surge (Dec 20):** was running invisibly (logic only, Debug.Log hooks). Now `Map/StrikeSurgeFX.cs` (added by
  GameManager on every peer) shows it: countdown chip under the clock from 1:00 out, a 10 s "STRIKE SURGE INCOMING"
  banner with a synthesized building tone, then a "STRIKE SURGE" slam, The Channel blazing pink/cyan with lightning,
  sparks and electric drain bursting along it, the map lit warmer and a low STRIKE hum for the 45 s. Schedule comes
  from the synced game clock (first 7:00, every 7 min). The river's damage zone floods 1.5 m wider per bank while it
  surges. Neon Blackout and Corporate Lockdown are still logic-only (no visuals yet).
- **Movement speed (Dec 20):** every champion walks at the same 3.6 m/s (`BaseHero.ChampionMoveSpeed`; minions 3.3).
  Only boots make anyone faster, and only the best pair counts. Ability, passive, corruption and objective speed-ups no
  longer add speed (slows still work). The per-hero `moveSpeed` values are kept but unused. Run animations follow the new speed.
- **Not playtested.** Numbers are first-pass. Expect "this hero is broken strong / useless" moments.
- **Greybox only.** Capsules and cubes until 3D models exist.
- **No ability VFX yet.** Every ability has a ClientRpc hook marked `/* hook */` where effects go.
- **Hero select uses concept-art portraits** (`Resources/Portraits/<name>.jpg`, 600×800, 3:4). Cards auto-size into an even grid
  (5 across on phones, max ~260 tall), names in their own strip, big art on the selected card. A hero with no portrait falls back to initials.
- **Match systems audit (Dec 9):** fountains heal their team fast and burn enemies; health bars over every hero, minion,
  tower, nexus and camp (grey = can't be damaged yet); towers fall outer → inner, defend a teammate being attacked, and
  hit minions 2x; VICTORY/DEFEAT screen; HUD HP/MP bars and cooldown sweeps actually move now (they had no sprite);
  round ability buttons with seconds left and the ability's name; cooldowns synced to joining players.
  Fixed: targets tracked by player id (all bots share id 0) in Rot, Oracle, Widow, Kuro, Nana, Nine, Prism; Naught
  Rewind / Oracle Already Written / Widow yank teleports; Cathedral/Naught/Nine/Oracle cooldown display.
- **Minions (Dec 9):** waves are 2 melee + 1 ranged per lane every 30 s (a siege minion joins every 3rd wave).
  Minions are ~0.95 m (half a hero), animate on a child Rig (bouncy walk, melee lunge, ranged neon bolt, topple-and-
  sink death before removal), purple hue for the Strip and blue for the Architecture. Turrets lock onto one minion
  until it dies and only shoot champions once no enemy minion is in range (or at once if you hit an enemy champion
  under them). **Models:** the Strip minion is Kayla's red demon (Mixamo rig: hover, backhand, punch, taunt) pulled
  toward purple; the Architecture minion is the LongLegs knight (run, idle, two sword attacks, death) pulled toward blue.
  Files in `Models/Minions/`; imported as Legacy animation (only the used clips), team shader `Shaders/MinionTeam`
  adds the hue and a neon rim. The demon has no death clip, so it topples procedurally.
- **Turrets (Dec 9):** Kayla's purple spire is now every Strip turret (Tier 1, Tier 2, Inhibitor × 3 lanes) and
  the Architecture turrets use the same spire re-coloured blue until her crystal turret (`blueside.glb`) is attached;
  drop it in `Models/Map/TowerArchitecture/` and it replaces the stand-in. Turrets are scaled to 4.2 m across,
  stand just off the lane centre, fire a team-coloured beam, and sink into a dark stump when destroyed (colliders
  and the minion path-block go with it). Her purple castle is now the Strip nexus. Melee minions can now reach
  towers and the nexus (range was measured to the centre, 2.5 m up).
- **Abilities, numbers, mana (Dec 9):** every ability on the 9 playable heroes now hits minions, jungle monsters and
  the Cathedral Signal too (towers/nexus still only take basic attacks and minions, like League). Single-target
  spells fall back to the nearest minion/monster when no champion is in reach; poisons and bleeds tick on them.
  Floating numbers: white = your basic attacks, orange physical, violet magic, gold true, red = damage you take,
  green = heals; damage over time merges into a few readable numbers. Mana cost pill on each ability button;
  a ready ability you can't afford turns slate blue with a red cost.
  **Still needs art/audio from Kayla:** a sharper Widow Eight concept image, a full-height Naught image (head is cut
  off in the current one), and hurt/death/dash sounds.
- **Kit popup on hero select:** tapping a card opens their role, faction, stage, difficulty, playstyle, passive and Q/W/E/R
  with cooldowns (text in `UI/HeroKits.cs`, written from each hero's script) and a neon green LOCK IN. Add an entry there for each new hero.
- **Sound effects: first 26 clips in** (`Resources/Audio/Sfx`, Dec 9). `HeroSfx` plays each hero's attack, Q/W/E/R, death, heals,
  stuns/roots and level-ups; towers and nexus have shot/destroyed sounds. Names come from the sound sheet: drop a file
  with a sheet name into that folder and it plays on the next build (a hero's own sound replaces the shared one).
- **Online = same Wi-Fi only** until Unity Relay/Lobby is added (one focused session).
- **Projectile/trap/turret slots** (e.g. Widget's sentry, Pockets' traps) get a generic projectile so nothing silently fails. Proper prefabs come with art.
- **Bot kills on towers/camps credit the host's Neon**, because bots are server-owned. Cosmetic for testing; fix with real matchmaking.
- **No client-side prediction yet.** The host feels instant; remote players feel their ping. That's fine for testing, and it's the next networking task before launch.
- **Casimir's W permanently shrinks enemy max HP and stacks**: probably unintended, needs a design call.

## What Claude can't do from here
- Run Unity (press Play, build APK/AAB). → **You, on laptop day** (see LAPTOP_DAY.md)
- Make 3D models / rigs / animations. → Meshy / Tripo + Mixamo, or a freelance modeler
- Create accounts (Unity, Unity Gaming Services, Play Console). → You
- Music. → You (already doing it)
