# Minion Art

Lane-minion models spawned by `Assets/Scripts/Minions/MinionSpawner.cs`
(`Minion`). Typically melee / caster / siege variants per team.

- Subfolder per minion type; `.fbx` / `.glb` (LFS).
- Low poly — many on screen at once. Share one material/atlas where possible.
- Prefab: model + `Minion` + `NetworkObject` under `Assets/Prefabs/Minions/`.
