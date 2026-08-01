# Objective Art

Art for the neutral map objectives driven by
`Assets/Scripts/Game/ObjectiveManager.cs` (`ObjectiveKind`).

| File | Objective | Notes |
|---|---|---|
| `FullCathedral.png` | `ObjectiveKind.FullCathedral` | Juggernaut / boss tier. The game-ending power objective (spawns ~20:00). Relocates between sites on a **Cathedral Migration** map event. |

Splashes here use the same uniform **1280×818** frame as hero art so objective
cards, banners and loading screens stay visually consistent.

Still to come: `CathedralSignal`, `DistributionPoint`, `ExtractionPoint`.

3D models for objectives go in `Assets/Art/Structures/` (or their own subfolder)
and are Git-LFS tracked — see `Assets/Art/README.md`.
