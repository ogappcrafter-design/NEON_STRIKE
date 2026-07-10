# Structure Art (Towers / Inhibitors / Nexus)

Models for the destructible structures driven by
`Assets/Scripts/Structures/` (`Tower`, `Inhibitor`, `Nexus`).

- One subfolder per structure type; team variants via material/tint or
  `_Architecture` / `_Strip` suffix (the two factions — see NeonTeam).
- Format: `.fbx` / `.glb` (LFS). Include a simple collider mesh.
- Prefab wiring: model + the matching structure script + `NetworkObject`,
  saved under `Assets/Prefabs/Structures/`.
