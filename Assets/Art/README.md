# NEON STRIKE — Art

Season 1 ships with **21 heroes**; later seasons add more. Hero art is delivered
as concept/splash art now, with 3D-rendered models layered in over time.

## Folder layout

| Folder | Contents |
|--------|----------|
| `Heroes/Splash/` | 2D hero splash art, normalized **1280×818** (ratio ≈ 1.565) |
| `Heroes/Models/<Hero>/` | Rigged 3D hero meshes (`.fbx`/`.glb`) + textures — **Git LFS** |
| `Environment/` | Map / terrain / props for THE CHANNEL |
| `Structures/` | Towers / inhibitors / nexus |
| `Minions/` | Lane minion variants |
| `VFX/` | Ability / hit / death effects |
| `Objectives/` | Neutral map objectives (Full Cathedral boss, etc.) |

Each folder has its own README with naming rules. Large binaries (`.fbx`, `.glb`,
`.blend`, `.psd`, audio, video) route to **Git LFS** automatically via the repo
`.gitattributes` — commit them from a local clone / GitHub Desktop, not chat.

## Conventions

- **Hero splash** — `Heroes/Splash/<Hero>.png` at a uniform **1280×818**.
  `<Hero>` matches the hero class name without the `Hero` suffix (e.g.
  `ChefKuro`, `NanaBlessed`, `BaddieBratty`, `ColtRaines`).
- `Heroes/hero_art_manifest.json` is the index the champion-select / HUD reads;
  a `null` splash means art is still pending (3D pass). `_futureHeroes` lists
  art received for heroes not in the Season-1 playable roster (e.g. ColtRaines).

All splash crops are produced at the **same size and shape** so the roster grid
and loading screens stay visually consistent — drop a new `<Hero>.png` at
1280×818 and flip its manifest entry from `null` to the path.

## Season-1 splash coverage — 17/21

| Lane | Have art | Pending |
|------|----------|---------|
| Angels | Lumen, Prism, Sunday | — |
| Babies | Nine, Static | — |
| Corrupted | — | Siren |
| CutieMenaces | Bubbles, Pockets | Chompy, Widget |
| DarkMysteries | Naught, Void | — |
| MadScientists | DrRot, Splice | — |
| Temptresses | BaddieBratty, Oracle, WidowEight | — |
| Wildcards | ChefKuro, Lullaby, NanaBlessed | Non |

**Pending (4):** Chompy, Non, Siren, Widget.

> Some pieces are annotated concept sheets (gadget callouts, e.g. Prism,
> Pockets); others are clean splashes. All are cropped to the identical
> 1280×818 frame so the grid stays consistent.
