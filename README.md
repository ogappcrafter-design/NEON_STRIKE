# NEON STRIKE

A 5v5 authoritative-server MOBA set on **THE STRIP** — a neon city defined by the
five-stage **STRIKE corruption** mechanic. Built in **Unity 2022 LTS** (client +
gameplay, Netcode for GameObjects) with a planned **Node.js** backend for
matchmaking, accounts, and progression.

> Status: **foundation + first wave of hero kits.** Core systems are in place and
> hero scripts are being added lane by lane. More heroes incoming.

## Architecture

Authoritative server model: the server owns all gameplay state; clients predict
locally and reconcile. All damage, healing, cooldowns, and crowd-control resolve
**server-side** via `[ServerRpc]`, and state is mirrored to clients through
`NetworkVariable`s for HUD and VFX.

### Project layout

```
Assets/Scripts/
├── Core/                      # Foundation every hero compiles against
│   ├── NeonEnums.cs           #   DamageType, StatusEffectType, BuffType, NeonTeam
│   ├── BaseHero.cs            #   abstract NetworkBehaviour — all 50 heroes inherit
│   ├── BuffManager.cs         #   stacking buff/debuff channels
│   ├── StatusEffectSystem.cs  #   hard CC + DoT + charm
│   ├── CorruptionSystem.cs    #   5-stage STRIKE progression
│   ├── NeonCurrency.cs        #   in-match economy ("Neon" = gold)
│   └── TeamManager.cs         #   client→team registry + hero lookup
└── Heroes/                    # One folder per "lane" (archetype family)
    ├── Angels/                #   Lumen, Prism
    ├── Babies/                #   Nine
    ├── Corrupted/             #   Siren
    ├── CutieMenaces/          #   Bubbles, Chompy, Pockets
    ├── DarkMysteries/         #   Naught
    ├── MadScientists/         #   Dr. Rot
    ├── Temptresses/           #   Baddie Bratty, Oracle
    └── Wildcards/             #   Chef Kuro, Lullaby, Nana Blessed, Non
```

### Hero anatomy

Each hero is a `BaseHero` subclass exposing `CastAbility(slot, targetPosition)`
for Q/W/E/R (slots 0-3). Tunable values live in a paired
`<Hero>AbilityData : ScriptableObject` so designers can balance without touching
code. Several heroes ship bespoke mechanic components:

| Component | Hero | Purpose |
|-----------|------|---------|
| `GriefMeter` | Baddie Bratty | 0-100 grief → Breaking Point crit |
| `WallRunController` | Lullaby | walk on walls/ceilings, height-advantage damage |
| `WindbreakerInventory` | Pockets | item/loot inventory mechanic |
| `CorruptionSystem` | all | live STRIKE stage, gates `Stage N+` ability branches |

## The STRIKE corruption stages

`0 Clean → 1 Gift → 2 Hunger → 3 Unmaking → 4 Architecture → 5 Cathedral`

Stage is both lore (where a hero starts) and a live power axis earned through
performance. Stage 1+ grants immunity to the liquid-STRIKE river (**The Channel**).

## Foundation API (for new hero kits)

`BaseHero` provides: `currentHP/maxHP/currentMP/maxMP/level/teamId`
(NetworkVariables), `moveSpeed/attackRange/armor/baseAttackDamage/abilityPower`,
`TakeDamageServerRpc(amount, type)`, `Heal(amount)`, `IsEnemy/IsAlly(other)`,
`GetDamageMultiplier()/GetHealingMultiplier()`, and handles to `buffManager`,
`statusEffects`, and `neonCurrency`.

- **Buffs:** `buffManager.AddBuff(id, BuffType, magnitude, duration)` —
  re-adding an id refreshes it (ideal for per-tick auras).
- **CC / DoT:** `statusEffects.ApplyEffectServerRpc(StatusEffectType, duration,
  magnitude, sourceClientId)` and `ApplyCharmWithSource(duration, source)`.

## Required Unity packages

- Netcode for GameObjects (NGO)

## Roadmap

- [ ] Remaining hero kits (toward the full roster of 50)
- [ ] Map: THE STRIP (lanes, The Channel, objectives, dynamic events)
- [ ] Minions, towers, jungle, vision/ward systems
- [ ] Node.js backend (matchmaking, sessions, accounts, leaderboards)
- [ ] Shop / item system, between-match progression, battle pass
- [ ] UI/UX (Champion Select, in-game HUD, end-game)
