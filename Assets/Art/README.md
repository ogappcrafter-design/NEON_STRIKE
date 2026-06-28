# NEON STRIKE — Art

Season 1 ships with **21 heroes**; later seasons add more. Hero art is being
delivered as concept art now, with 3D-rendered art replacing the remaining
slots over time.

## Conventions

- **Hero splash** — `Heroes/Splash/<Hero>.png`, normalized to a uniform
  **1280×818** (ratio ≈ 1.565). `<Hero>` matches the hero class name without the
  `Hero` suffix (e.g. `ChefKuro`, `NanaBlessed`, `Bubbles`).
- `Heroes/hero_art_manifest.json` is the index the champion-select / HUD reads;
  a `null` splash means art is still pending (3D pass).

All splash crops are produced at the **same size and shape** so the roster grid
and loading screens stay visually consistent — drop a new `<Hero>.png` at
1280×818 and flip its manifest entry from `null` to the path.

## Current splash art (Season 1)

| Hero | Lane | File |
|------|------|------|
| Lullaby | Wildcards | `Heroes/Splash/Lullaby.png` |
| Nana Blessed | Wildcards | `Heroes/Splash/NanaBlessed.png` |
| Chef Kuro | Wildcards | `Heroes/Splash/ChefKuro.png` |
| Bubbles | CutieMenaces | `Heroes/Splash/Bubbles.png` |

> The Chef Kuro and Bubbles pieces are annotated concept sheets (gadget
> callouts); Lullaby and Nana are clean splashes. All four are cropped to the
> identical 1280×818 frame. Promo art, when supplied, lands in `Promo/` for
> menu backgrounds / loading screens.
